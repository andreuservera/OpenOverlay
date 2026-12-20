using System.Text;

namespace IRacingOverlay.Sdk.Interop;

/// <summary>
/// Pure byte-buffer parsing for the irsdk shared-memory layout. Kept free of any
/// memory-mapped-file / OS dependency so it can be unit tested against synthetic buffers.
/// </summary>
public static class IrsdkParser
{
    // iRacing used to write the session-info YAML blob in the Windows-1252 codepage, and now writes
    // it in UTF-8 (WeekendInfo reads "Encoding: UTF8", seen from build 2026.12.08). Each read as the
    // other garbles names: 1252 read as UTF-8 turns é into a replacement glyph, and UTF-8 read as
    // 1252 turns "Nicolás" into "NicolÃ¡s" (seen live at Spa, 2026-12-12). So the blob is read as
    // UTF-8 when it is valid UTF-8, and as 1252 otherwise: real 1252 text with any accent in it is
    // almost never valid UTF-8. A blob that declares "Encoding: UTF8" is read as UTF-8 even when it
    // isn't valid, though: iRacing cuts Initials to two bytes, splitting a multi-byte letter
    // ("Karel Šejnoha" gives Initials "K\xC5", Watkins Glen, 2026-12-20), and that one stray byte
    // sent the whole blob to 1252, garbling every accented name. The broken letter is dropped
    // instead. Registering the codepages provider is required on .NET Core/5+,
    // where 1252 isn't available by default. Both steps must happen in the static constructor's
    // *body* — a field initializer runs before it, not after, so GetEncoding(1252) would fail if it
    // ran as a field initializer instead.
    private static readonly Encoding LegacySessionInfoEncoding;
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
    private static readonly Encoding LenientUtf8 = new UTF8Encoding(false, throwOnInvalidBytes: false);

    // How far into the blob to look for WeekendInfo's "Encoding: UTF8": it is the first key, a few
    // bytes in.
    private const int EncodingDeclarationWindow = 256;

    static IrsdkParser()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        LegacySessionInfoEncoding = Encoding.GetEncoding(1252);
    }

    public static IrsdkHeader ParseHeader(ReadOnlySpan<byte> buffer)
    {
        var varBufs = new IrsdkVarBuf[IrsdkConstants.MaxBufs];
        for (var i = 0; i < IrsdkConstants.MaxBufs; i++)
        {
            var entryOffset = IrsdkConstants.HeaderVarBufArrayOffset + i * IrsdkConstants.VarBufEntrySize;
            var tickCount = ReadInt32(buffer, entryOffset);
            var bufOffset = ReadInt32(buffer, entryOffset + 4);
            varBufs[i] = new IrsdkVarBuf(tickCount, bufOffset);
        }

        return new IrsdkHeader
        {
            Version = ReadInt32(buffer, IrsdkConstants.HeaderVerOffset),
            Status = ReadInt32(buffer, IrsdkConstants.HeaderStatusOffset),
            TickRate = ReadInt32(buffer, IrsdkConstants.HeaderTickRateOffset),
            SessionInfoUpdate = ReadInt32(buffer, IrsdkConstants.HeaderSessionInfoUpdateOffset),
            SessionInfoLen = ReadInt32(buffer, IrsdkConstants.HeaderSessionInfoLenOffset),
            SessionInfoOffset = ReadInt32(buffer, IrsdkConstants.HeaderSessionInfoOffsetOffset),
            NumVars = ReadInt32(buffer, IrsdkConstants.HeaderNumVarsOffset),
            VarHeaderOffset = ReadInt32(buffer, IrsdkConstants.HeaderVarHeaderOffsetOffset),
            NumBuf = ReadInt32(buffer, IrsdkConstants.HeaderNumBufOffset),
            BufLen = ReadInt32(buffer, IrsdkConstants.HeaderBufLenOffset),
            VarBufs = varBufs,
        };
    }

    public static List<IrsdkVarHeader> ParseVarHeaders(ReadOnlySpan<byte> buffer, int varHeaderOffset, int numVars)
    {
        var result = new List<IrsdkVarHeader>(numVars);
        for (var i = 0; i < numVars; i++)
        {
            var entryOffset = varHeaderOffset + i * IrsdkConstants.VarHeaderEntrySize;
            var type = (IrsdkVarType)ReadInt32(buffer, entryOffset + IrsdkConstants.VarHeaderTypeOffset);
            var offset = ReadInt32(buffer, entryOffset + IrsdkConstants.VarHeaderOffsetOffset);
            var count = ReadInt32(buffer, entryOffset + IrsdkConstants.VarHeaderCountOffset);
            var countAsTime = buffer[entryOffset + IrsdkConstants.VarHeaderCountAsTimeOffset] != 0;
            var name = ReadFixedString(buffer, entryOffset + IrsdkConstants.VarHeaderNameOffset, IrsdkConstants.MaxString);
            var desc = ReadFixedString(buffer, entryOffset + IrsdkConstants.VarHeaderDescOffset, IrsdkConstants.MaxDesc);
            var unit = ReadFixedString(buffer, entryOffset + IrsdkConstants.VarHeaderUnitOffset, IrsdkConstants.MaxString);

            result.Add(new IrsdkVarHeader
            {
                Type = type,
                Offset = offset,
                Count = count,
                CountAsTime = countAsTime,
                Name = name,
                Description = desc,
                Unit = unit,
            });
        }

        return result;
    }

    /// <summary>
    /// Whether every region the header points at lies inside a mapping of <paramref name="capacity"/>
    /// bytes. False while the sim is still initialising the block (or if it is corrupt); reading
    /// through such a header would throw or return garbage.
    /// </summary>
    public static bool IsPlausible(IrsdkHeader header, long capacity)
    {
        if (header.NumVars is <= 0 or > MaxPlausibleVars
            || header.BufLen <= 0
            || header.NumBuf is < 1 or > IrsdkConstants.MaxBufs
            || header.SessionInfoLen < 0
            || !Fits(header.VarHeaderOffset, (long)header.NumVars * IrsdkConstants.VarHeaderEntrySize, capacity)
            || !Fits(header.SessionInfoOffset, header.SessionInfoLen, capacity))
        {
            return false;
        }

        for (var i = 0; i < header.NumBuf; i++)
        {
            if (!Fits(header.VarBufs[i].BufOffset, header.BufLen, capacity))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Name to header for every variable that lies entirely inside a tick buffer of
    /// <paramref name="bufLen"/> bytes. Entries that don't, or that repeat a name, are dropped rather
    /// than left to throw (or read a neighbour's bytes) on every tick.</summary>
    public static Dictionary<string, IrsdkVarHeader> BuildVarMap(IEnumerable<IrsdkVarHeader> headers, int bufLen)
    {
        var map = new Dictionary<string, IrsdkVarHeader>(StringComparer.Ordinal);
        foreach (var header in headers)
        {
            var size = ElementSize(header.Type);
            if (size == 0
                || string.IsNullOrEmpty(header.Name)
                || header.Count <= 0
                || header.Offset < 0
                || header.Offset + ((long)size * header.Count) > bufLen)
            {
                continue;
            }

            map.TryAdd(header.Name, header);
        }

        return map;
    }

    private const int MaxPlausibleVars = 10_000;

    private static bool Fits(long offset, long length, long capacity) =>
        offset >= 0 && length >= 0 && offset + length <= capacity;

    private static int ElementSize(IrsdkVarType type) => type switch
    {
        IrsdkVarType.Char or IrsdkVarType.Bool => 1,
        IrsdkVarType.Int or IrsdkVarType.BitField or IrsdkVarType.Float => 4,
        IrsdkVarType.Double => 8,
        _ => 0,
    };

    public static string ReadSessionInfoYaml(ReadOnlySpan<byte> buffer, int sessionInfoOffset, int sessionInfoLen)
    {
        var slice = buffer.Slice(sessionInfoOffset, sessionInfoLen);
        // The block is null-padded; trim at the first NUL so YAML parsers don't choke on trailing garbage.
        var nul = slice.IndexOf((byte)0);
        if (nul >= 0)
        {
            slice = slice[..nul];
        }

        try
        {
            return StrictUtf8.GetString(slice);
        }
        catch (DecoderFallbackException)
        {
            if (DeclaresUtf8(slice))
            {
                return LenientUtf8.GetString(slice).Replace("\uFFFD", "");
            }

            return LegacySessionInfoEncoding.GetString(slice);
        }
    }

    private static bool DeclaresUtf8(ReadOnlySpan<byte> yaml)
    {
        var head = yaml[..Math.Min(yaml.Length, EncodingDeclarationWindow)];
        return head.IndexOf("Encoding: UTF8"u8) >= 0;
    }

    private static int ReadInt32(ReadOnlySpan<byte> buffer, int offset) =>
        BitConverter.ToInt32(buffer.Slice(offset, 4));

    private static string ReadFixedString(ReadOnlySpan<byte> buffer, int offset, int maxLength)
    {
        var slice = buffer.Slice(offset, maxLength);
        var nul = slice.IndexOf((byte)0);
        if (nul >= 0)
        {
            slice = slice[..nul];
        }

        return Encoding.ASCII.GetString(slice);
    }
}
