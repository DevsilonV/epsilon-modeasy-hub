using System.Buffers.Binary;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>Una imagen del grupo de iconos: ancho en px (256 se guarda como 0), bits por píxel y bytes del recurso.</summary>
public sealed record IconSpec(int Width, int Bits, byte[] Data);

/// <summary>
/// Construye .exe mínimos en memoria para probar el lector de iconos. Solo cabeceras PE y una sección
/// .rsrc: no son ejecutables reales.
/// Disposición: cabecera MZ, cabecera PE en 0x80, una sección en el desplazamiento <c>0x200 + padding</c>.
/// </summary>
public static class PeTestFile
{
    private const int PeHeaderOffset = 0x80;
    private const uint SectionRva = 0x1000;
    private const int HeadersSize = 0x200;

    private const uint RtIcon = 3;
    private const uint RtGroupIcon = 14;
    private const uint SubdirectoryFlag = 0x80000000;

    public static byte[] WithIcons(IconSpec[] icons, bool pe32 = false, int paddingBytes = 0) =>
        Build(BuildResources(icons, includeGroup: true, declaredFirstIconSize: null), pe32, paddingBytes);

    /// <summary>PE válido sin directorio de recursos.</summary>
    public static byte[] WithoutResources() => Build(resources: null, pe32: false, paddingBytes: 0);

    /// <summary>Hay iconos (RT_ICON) pero ningún grupo (RT_GROUP_ICON).</summary>
    public static byte[] WithoutGroupIcon() =>
        Build(BuildResources([new IconSpec(32, 32, Png(32))], includeGroup: false, declaredFirstIconSize: null), false, 0);

    /// <summary>El primer icono dice ocupar más que todo el archivo (2 MiB: por debajo del tope de 4 MiB).</summary>
    public static byte[] WithOversizedIconEntry() =>
        Build(BuildResources([new IconSpec(32, 32, Png(32))], includeGroup: true, declaredFirstIconSize: 2 * 1024 * 1024), false, 0);

    /// <summary>Las entradas del directorio raíz apuntan otra vez al propio directorio raíz.</summary>
    public static byte[] WithCyclicResourceDirectory()
    {
        var rsrc = new byte[16 + 2 * 8];
        BinaryPrimitives.WriteUInt16LittleEndian(rsrc.AsSpan(14), 2);
        WriteEntry(rsrc, 16, RtIcon, 0, subdirectory: true);
        WriteEntry(rsrc, 24, RtGroupIcon, 0, subdirectory: true);
        return Build(rsrc, false, 0);
    }

    /// <summary>Un PNG falso: firma, cabecera IHDR con el tamaño y unos bytes de relleno.</summary>
    public static byte[] Png(int size)
    {
        var png = new byte[8 + 25 + 16];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(8), 13);
        "IHDR"u8.CopyTo(png.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16), (uint)size);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20), (uint)size);
        png.AsSpan(33).Fill((byte)size);
        return png;
    }

    /// <summary>Un DIB falso: BITMAPINFOHEADER (altura doble, como en los iconos) y unos bytes de píxeles.</summary>
    public static byte[] Dib(int size, int bits = 32)
    {
        var dib = new byte[40 + 16];
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(0), 40);
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(4), size);
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(8), size * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(14), (ushort)bits);
        dib.AsSpan(40).Fill((byte)(size ^ bits));
        return dib;
    }

    private static byte[] Build(byte[]? resources, bool pe32, int paddingBytes)
    {
        var rawOffset = HeadersSize + paddingBytes;
        var rsrcLength = resources?.Length ?? 0;
        var file = new byte[rawOffset + rsrcLength];

        file[0] = (byte)'M';
        file[1] = (byte)'Z';
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(0x3C), PeHeaderOffset);

        var pe = PeHeaderOffset;
        "PE\0\0"u8.CopyTo(file.AsSpan(pe));
        var optionalSize = pe32 ? 96 + 16 * 8 : 112 + 16 * 8;
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(pe + 4), pe32 ? (ushort)0x14C : (ushort)0x8664);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(pe + 6), resources is null ? (ushort)0 : (ushort)1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(pe + 20), (ushort)optionalSize);

        var opt = pe + 24;
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(opt), pe32 ? (ushort)0x10B : (ushort)0x20B);
        var dirsOffset = opt + (pe32 ? 96 : 112);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(dirsOffset - 4), 16); // NumberOfRvaAndSizes

        if (resources is null)
            return file;

        // Directorio de datos 2 = recursos.
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(dirsOffset + 2 * 8), SectionRva);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(dirsOffset + 2 * 8 + 4), (uint)rsrcLength);

        var section = opt + optionalSize;
        ".rsrc"u8.CopyTo(file.AsSpan(section));
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(section + 8), (uint)rsrcLength);   // VirtualSize
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(section + 12), SectionRva);         // VirtualAddress
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(section + 16), (uint)rsrcLength);   // SizeOfRawData
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(section + 20), (uint)rawOffset);    // PointerToRawData

        resources.CopyTo(file, rawOffset);
        return file;
    }

    /// <summary>
    /// Sección .rsrc: raíz → tipo (RT_ICON, RT_GROUP_ICON) → id → idioma → entrada de datos → bytes.
    /// Los iconos tienen ids 1..N; el grupo tiene id 1.
    /// </summary>
    private static byte[] BuildResources(IconSpec[] icons, bool includeGroup, uint? declaredFirstIconSize)
    {
        var group = BuildGroup(icons);
        var typeCount = includeGroup ? 2 : 1;
        var n = icons.Length;
        var leafCount = n + (includeGroup ? 1 : 0);

        var root = 0;
        var iconTypeDir = root + 16 + typeCount * 8;
        var groupTypeDir = iconTypeDir + 16 + n * 8;
        var langDirs = groupTypeDir + (includeGroup ? 16 + 8 : 0);
        var dataEntries = langDirs + leafCount * (16 + 8);
        var blobs = dataEntries + leafCount * 16;
        var total = blobs + icons.Sum(i => i.Data.Length) + (includeGroup ? group.Length : 0);

        var r = new byte[total];

        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(root + 14), (ushort)typeCount);
        WriteEntry(r, root + 16, RtIcon, iconTypeDir, subdirectory: true);
        if (includeGroup)
            WriteEntry(r, root + 24, RtGroupIcon, groupTypeDir, subdirectory: true);

        var blob = blobs;
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(iconTypeDir + 14), (ushort)n);
        for (var i = 0; i < n; i++)
        {
            var lang = langDirs + i * 24;
            var data = dataEntries + i * 16;
            WriteEntry(r, iconTypeDir + 16 + i * 8, (uint)(i + 1), lang, subdirectory: true);
            WriteLangDir(r, lang, data);
            var size = i == 0 && declaredFirstIconSize is not null ? declaredFirstIconSize.Value : (uint)icons[i].Data.Length;
            WriteDataEntry(r, data, SectionRva + (uint)blob, size);
            icons[i].Data.CopyTo(r, blob);
            blob += icons[i].Data.Length;
        }

        if (includeGroup)
        {
            var lang = langDirs + n * 24;
            var data = dataEntries + n * 16;
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(groupTypeDir + 14), 1);
            WriteEntry(r, groupTypeDir + 16, 1, lang, subdirectory: true);
            WriteLangDir(r, lang, data);
            WriteDataEntry(r, data, SectionRva + (uint)blob, (uint)group.Length);
            group.CopyTo(r, blob);
        }

        return r;
    }

    /// <summary>GRPICONDIR: 6 bytes de cabecera y 14 por imagen.</summary>
    private static byte[] BuildGroup(IconSpec[] icons)
    {
        var g = new byte[6 + icons.Length * 14];
        BinaryPrimitives.WriteUInt16LittleEndian(g.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(g.AsSpan(4), (ushort)icons.Length);
        for (var i = 0; i < icons.Length; i++)
        {
            var e = 6 + i * 14;
            g[e] = (byte)(icons[i].Width >= 256 ? 0 : icons[i].Width);
            g[e + 1] = g[e];
            BinaryPrimitives.WriteUInt16LittleEndian(g.AsSpan(e + 4), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(g.AsSpan(e + 6), (ushort)icons[i].Bits);
            BinaryPrimitives.WriteUInt32LittleEndian(g.AsSpan(e + 8), (uint)icons[i].Data.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(g.AsSpan(e + 12), (ushort)(i + 1));
        }
        return g;
    }

    private static void WriteLangDir(byte[] r, int dir, int dataEntry)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(dir + 14), 1);
        WriteEntry(r, dir + 16, 0x409, dataEntry, subdirectory: false);
    }

    private static void WriteEntry(byte[] r, int at, uint id, int target, bool subdirectory)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(at), id);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(at + 4), (uint)target | (subdirectory ? SubdirectoryFlag : 0));
    }

    private static void WriteDataEntry(byte[] r, int at, uint rva, uint size)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(at), rva);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(at + 4), size);
    }
}
