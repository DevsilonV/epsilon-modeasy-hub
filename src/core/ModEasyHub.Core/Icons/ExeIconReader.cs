using System.Buffers.Binary;

namespace ModEasyHub.Core.Icons;

/// <summary>
/// Saca el icono de un .exe leyendo a mano los recursos del PE (RT_GROUP_ICON y RT_ICON).
/// No usa llamadas de Windows, así que funciona igual en Linux.
/// Solo lee cabeceras y la sección de recursos, en rangos pequeños: nunca el archivo entero.
/// </summary>
public static class ExeIconReader
{
    /// <summary>Un icono más grande se descarta (los de 256 px en PNG rondan los 100 KB).</summary>
    public const int MaxIconBytes = 4 * 1024 * 1024;

    private const uint RtIcon = 3;
    private const uint RtGroupIcon = 14;
    private const uint HighBit = 0x80000000;
    private const int ResourceDataDirectory = 2;

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Devuelve la imagen más grande del primer grupo de iconos: el PNG tal cual, o el DIB envuelto
    /// en un .ico de una sola imagen. Devuelve null si no hay icono o el archivo no es un PE válido.
    /// No lanza ante datos inválidos; los errores de E/S del propio stream sí se propagan.
    /// </summary>
    public static byte[]? TryReadLargestIcon(Stream exe)
    {
        if (!exe.CanRead || !exe.CanSeek)
            return null;

        var pe = PeFile.TryOpen(exe);
        if (pe is null)
            return null;

        var groupType = pe.FindTypeDirectory(RtGroupIcon);
        var iconType = pe.FindTypeDirectory(RtIcon);
        if (groupType is null || iconType is null)
            return null;

        var group = pe.ReadLeaf(groupType.Value, wantedId: null);
        if (group is null || group.Length < 6)
            return null;

        var best = PickLargest(group);
        if (best is null)
            return null;

        var image = pe.ReadLeaf(iconType.Value, wantedId: best.Value.Id);
        if (image is null)
            return null;

        return image.AsSpan().StartsWith(PngSignature) ? image : WrapDibInIco(image, group.AsSpan(best.Value.EntryOffset, 12));
    }

    /// <summary>GRPICONDIR: 6 bytes de cabecera y 14 por imagen. Mayor ancho (0 = 256) y, a igual ancho, más bits.</summary>
    private static (ushort Id, int EntryOffset)? PickLargest(byte[] group)
    {
        int count = BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(4));
        (ushort Id, int EntryOffset)? best = null;
        int bestWidth = -1, bestBits = -1;

        for (var i = 0; i < count && 6 + (i + 1) * 14 <= group.Length; i++)
        {
            var e = 6 + i * 14;
            var width = group[e] == 0 ? 256 : group[e];
            int bits = BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(e + 6));
            if (width > bestWidth || (width == bestWidth && bits > bestBits))
            {
                best = (BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(e + 12)), e);
                bestWidth = width;
                bestBits = bits;
            }
        }

        return best;
    }

    /// <summary>
    /// .ico de una imagen: ICONDIR (6 bytes) + ICONDIRENTRY (16) + DIB. La entrada copia los 12 primeros
    /// bytes de la del grupo (tamaño, colores, planos, bits) y apunta al desplazamiento 22.
    /// </summary>
    private static byte[] WrapDibInIco(byte[] dib, ReadOnlySpan<byte> groupEntry)
    {
        var ico = new byte[22 + dib.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(ico.AsSpan(4), 1);
        groupEntry.CopyTo(ico.AsSpan(6));
        BinaryPrimitives.WriteUInt32LittleEndian(ico.AsSpan(14), (uint)dib.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(ico.AsSpan(18), 22);
        dib.CopyTo(ico, 22);
        return ico;
    }

    /// <summary>Lectura acotada de un PE: cada desplazamiento y tamaño se valida contra la longitud del stream.</summary>
    private sealed class PeFile
    {
        private readonly Stream _stream;
        private readonly (uint Va, uint RawSize, uint RawPointer)[] _sections;
        private readonly long _resourceRoot;

        private PeFile(Stream stream, (uint, uint, uint)[] sections, long resourceRoot)
        {
            _stream = stream;
            _sections = sections;
            _resourceRoot = resourceRoot;
        }

        public static PeFile? TryOpen(Stream stream)
        {
            var dos = Read(stream, 0, 0x40);
            if (dos is null || dos[0] != 'M' || dos[1] != 'Z')
                return null;

            long peOffset = BinaryPrimitives.ReadUInt32LittleEndian(dos.AsSpan(0x3C));
            var coff = Read(stream, peOffset, 24);
            if (coff is null || BinaryPrimitives.ReadUInt32LittleEndian(coff) != 0x00004550) // "PE\0\0"
                return null;

            int sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(coff.AsSpan(6));
            int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(coff.AsSpan(20));
            var optionalOffset = peOffset + 24;
            var optional = Read(stream, optionalOffset, optionalSize);
            if (optional is null || optional.Length < 2)
                return null;

            int dirsStart = BinaryPrimitives.ReadUInt16LittleEndian(optional) switch
            {
                0x10B => 96,  // PE32
                0x20B => 112, // PE32+
                _ => -1
            };
            if (dirsStart < 0 || optional.Length < dirsStart + (ResourceDataDirectory + 1) * 8)
                return null;
            if (BinaryPrimitives.ReadUInt32LittleEndian(optional.AsSpan(dirsStart - 4)) <= ResourceDataDirectory)
                return null;

            var resourceRva = BinaryPrimitives.ReadUInt32LittleEndian(optional.AsSpan(dirsStart + ResourceDataDirectory * 8));
            if (resourceRva == 0)
                return null;

            var table = Read(stream, optionalOffset + optionalSize, sectionCount * 40);
            if (table is null)
                return null;

            var sections = new (uint, uint, uint)[sectionCount];
            for (var i = 0; i < sectionCount; i++)
            {
                var s = table.AsSpan(i * 40);
                sections[i] = (
                    BinaryPrimitives.ReadUInt32LittleEndian(s[12..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(s[16..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(s[20..]));
            }

            var root = RvaToOffset(sections, resourceRva);
            return root is null ? null : new PeFile(stream, sections, root.Value);
        }

        /// <summary>Nivel 1 del directorio de recursos: el subdirectorio de un tipo (sin nombre, por id).</summary>
        public long? FindTypeDirectory(uint type)
        {
            foreach (var (id, target, isDirectory) in Entries(_resourceRoot))
                if (id == type && isDirectory)
                    return target;
            return null;
        }

        /// <summary>
        /// Niveles 2 y 3: nombre (el primero, o el id pedido) → idioma (el primero) → datos.
        /// Lo que no tenga esa forma exacta se rechaza; así un directorio cíclico no puede atrapar al lector.
        /// </summary>
        public byte[]? ReadLeaf(long typeDirectory, uint? wantedId)
        {
            foreach (var (id, nameTarget, nameIsDirectory) in Entries(typeDirectory))
            {
                if (wantedId is not null && id != wantedId)
                    continue;
                if (!nameIsDirectory)
                    return null;

                var language = Entries(nameTarget).Select(e => ((uint Id, long Target, bool IsDirectory)?)e).FirstOrDefault();
                if (language is null || language.Value.IsDirectory)
                    return null;

                var dataEntry = Read(_stream, language.Value.Target, 8);
                if (dataEntry is null)
                    return null;

                var rva = BinaryPrimitives.ReadUInt32LittleEndian(dataEntry);
                var size = BinaryPrimitives.ReadUInt32LittleEndian(dataEntry.AsSpan(4));
                if (size == 0 || size > MaxIconBytes)
                    return null;

                var offset = RvaToOffset(_sections, rva);
                return offset is null ? null : Read(_stream, offset.Value, (int)size);
            }

            return null;
        }

        /// <summary>
        /// Entradas de un directorio, leídas de una en una (un número de entradas enorme no reserva memoria).
        /// Ids con el bit alto son nombres de texto: se devuelven tal cual y nunca coinciden con un id numérico.
        /// </summary>
        private IEnumerable<(uint Id, long Target, bool IsDirectory)> Entries(long directory)
        {
            var header = Read(_stream, directory, 16);
            if (header is null)
                yield break;

            var count = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(12))
                        + BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(14));
            for (var i = 0; i < count; i++)
            {
                var entry = Read(_stream, directory + 16 + i * 8L, 8);
                if (entry is null)
                    yield break;

                var id = BinaryPrimitives.ReadUInt32LittleEndian(entry);
                var target = BinaryPrimitives.ReadUInt32LittleEndian(entry.AsSpan(4));
                yield return (id, _resourceRoot + (target & ~HighBit), (target & HighBit) != 0);
            }
        }

        /// <summary>Traduce una dirección virtual a un desplazamiento en el archivo, dentro de los datos de una sección.</summary>
        private static long? RvaToOffset((uint Va, uint RawSize, uint RawPointer)[] sections, uint rva)
        {
            foreach (var (va, rawSize, rawPointer) in sections)
                if (rva >= va && rva - va < rawSize)
                    return (long)rawPointer + (rva - va);
            return null;
        }

        /// <summary>Lee exactamente <paramref name="count"/> bytes en <paramref name="offset"/>, o null si no caben en el stream.</summary>
        private static byte[]? Read(Stream stream, long offset, int count)
        {
            if (offset < 0 || count < 0 || offset > stream.Length - count)
                return null;

            var buffer = new byte[count];
            stream.Position = offset;
            stream.ReadExactly(buffer);
            return buffer;
        }
    }
}
