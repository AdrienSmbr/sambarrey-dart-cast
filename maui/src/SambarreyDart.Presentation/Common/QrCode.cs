using System.Globalization;
using System.Text;

namespace SambarreyDart.Presentation.Common;

/// <summary>
/// Un QR code, réduit à ce dont l'app a besoin : une adresse web en mode octet, correction moyenne (M),
/// versions 1 à 6, soit 106 octets au plus. Au-delà il faudrait les blocs inégaux et l'information de version.
/// </summary>
public sealed class QrCode
{
    /// <summary>Marge blanche exigée autour du code, en modules.</summary>
    public const int QuietZone = 4;

    /// <summary>Par version, au niveau M : nombre de blocs, octets de données et de correction par bloc.</summary>
    private static readonly (int Blocks, int Data, int Correction)[] Layouts =
        [(1, 16, 10), (1, 28, 16), (1, 44, 26), (2, 32, 18), (2, 43, 24), (4, 27, 16)];

    private readonly bool[] _dark;

    /// <summary>Modules imposés par la norme (repères, format) : ni données ni masque dessus.</summary>
    private readonly bool[] _reserved;

    private QrCode(int version)
    {
        Version = version;
        Size = 17 + (4 * version);
        _dark = new bool[Size * Size];
        _reserved = new bool[Size * Size];
    }

    public int Version { get; }

    /// <summary>Nombre de modules par côté, sans la marge.</summary>
    public int Size { get; }

    /// <summary>Vrai si le module de la colonne <paramref name="x"/>, ligne <paramref name="y"/>, est noir.</summary>
    public bool this[int x, int y] => _dark[(y * Size) + x];

    /// <exception cref="ArgumentException">Le texte dépasse ce que contient la version 6.</exception>
    public static QrCode Encode(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        for (var version = 1; version <= Layouts.Length; version++)
        {
            var (blocks, data, _) = Layouts[version - 1];
            // 4 bits de mode et 8 bits de longueur : deux octets avec le terminateur.
            if (bytes.Length + 2 > blocks * data) continue;

            var code = new QrCode(version);
            code.DrawFixedPatterns();
            code.DrawData(Codewords(bytes, Layouts[version - 1]));
            code.ApplyBestMask();
            return code;
        }

        throw new ArgumentException("Texte trop long pour ce QR code.", nameof(text));
    }

    /// <summary>
    /// Tous les modules noirs en un seul tracé SVG, une unité par module, marge comprise :
    /// la zone de dessin va de 0 à <c>Size + 2 × QuietZone</c>.
    /// </summary>
    public string ToSvgPath()
    {
        var path = new StringBuilder();
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (!this[x, y]) continue;
                var start = x;
                while (x + 1 < Size && this[x + 1, y]) x++;
                var length = x - start + 1;
                path.Append(CultureInfo.InvariantCulture, $"M{start + QuietZone} {y + QuietZone}h{length}v1h-{length}z");
            }
        }

        return path.ToString();
    }

    // ------------------------------------------------------------- DONNÉES

    private static byte[] Codewords(byte[] bytes, (int Blocks, int Data, int Correction) layout)
    {
        var capacity = layout.Blocks * layout.Data;
        var data = new byte[capacity];

        // En-tête : mode octet (0100) puis longueur, donc tout le texte est décalé d'un demi-octet.
        data[0] = (byte)(0x40 | (bytes.Length >> 4));
        data[1] = (byte)(bytes.Length << 4);
        for (var i = 0; i < bytes.Length; i++)
        {
            data[i + 1] |= (byte)(bytes[i] >> 4);
            data[i + 2] = (byte)(bytes[i] << 4);
        }

        for (int i = bytes.Length + 2, pad = 0xEC; i < capacity; i++, pad ^= 0xEC ^ 0x11) data[i] = (byte)pad;

        var generator = ReedSolomonGenerator(layout.Correction);
        var corrections = new byte[layout.Blocks][];
        for (var block = 0; block < layout.Blocks; block++)
        {
            corrections[block] = ReedSolomonRemainder(data.AsSpan(block * layout.Data, layout.Data), generator);
        }

        // Les blocs sont entrelacés octet par octet : une tache n'en abîme aucun en entier.
        var result = new byte[layout.Blocks * (layout.Data + layout.Correction)];
        var next = 0;
        for (var i = 0; i < layout.Data; i++)
        {
            for (var block = 0; block < layout.Blocks; block++) result[next++] = data[(block * layout.Data) + i];
        }

        for (var i = 0; i < layout.Correction; i++)
        {
            for (var block = 0; block < layout.Blocks; block++) result[next++] = corrections[block][i];
        }

        return result;
    }

    /// <summary>Coefficients du polynôme générateur, sans le terme dominant (toujours 1).</summary>
    private static byte[] ReedSolomonGenerator(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        byte root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = Multiply(result[j], root);
                if (j + 1 < degree) result[j] ^= result[j + 1];
            }

            root = Multiply(root, 2);
        }

        return result;
    }

    private static byte[] ReedSolomonRemainder(ReadOnlySpan<byte> data, byte[] generator)
    {
        var remainder = new byte[generator.Length];
        foreach (var value in data)
        {
            var factor = (byte)(value ^ remainder[0]);
            Array.Copy(remainder, 1, remainder, 0, remainder.Length - 1);
            remainder[^1] = 0;
            for (var i = 0; i < generator.Length; i++) remainder[i] ^= Multiply(generator[i], factor);
        }

        return remainder;
    }

    /// <summary>Produit dans GF(2^8), polynôme 0x11D.</summary>
    private static byte Multiply(byte a, byte b)
    {
        var product = 0;
        for (var i = 7; i >= 0; i--)
        {
            product = (product << 1) ^ ((product >> 7) * 0x11D);
            product ^= ((b >> i) & 1) * a;
        }

        return (byte)product;
    }

    // -------------------------------------------------------------- DESSIN

    private void DrawFixedPatterns()
    {
        for (var i = 0; i < Size; i++)
        {
            Reserve(6, i, i % 2 == 0);
            Reserve(i, 6, i % 2 == 0);
        }

        DrawFinder(3, 3);
        DrawFinder(Size - 4, 3);
        DrawFinder(3, Size - 4);

        // De la version 2 à la 6, un seul repère d'alignement, près du coin libre.
        if (Version > 1)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    Reserve(Size - 7 + dx, Size - 7 + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            }
        }

        // Réserve les emplacements du format ; sa valeur dépend du masque, choisi plus tard.
        DrawFormat(0);
    }

    private void DrawFinder(int centerX, int centerY)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                var (x, y) = (centerX + dx, centerY + dy);
                if (x < 0 || x >= Size || y < 0 || y >= Size) continue;
                var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                Reserve(x, y, distance is not (2 or 4));
            }
        }
    }

    private void DrawFormat(int mask)
    {
        // Niveau M = 00, suivi du masque, d'un code BCH(15,5) et du brouillage de la norme.
        var remainder = mask;
        for (var i = 0; i < 10; i++) remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
        var bits = ((mask << 10) | remainder) ^ 0x5412;
        bool Bit(int index) => ((bits >> index) & 1) != 0;

        for (var i = 0; i <= 5; i++) Reserve(8, i, Bit(i));
        Reserve(8, 7, Bit(6));
        Reserve(8, 8, Bit(7));
        Reserve(7, 8, Bit(8));
        for (var i = 9; i < 15; i++) Reserve(14 - i, 8, Bit(i));

        for (var i = 0; i < 8; i++) Reserve(Size - 1 - i, 8, Bit(i));
        for (var i = 8; i < 15; i++) Reserve(8, Size - 15 + i, Bit(i));
        Reserve(8, Size - 8, true);
    }

    /// <summary>Remplit les modules libres en zigzag, par colonnes doubles, depuis le coin bas droit.</summary>
    private void DrawData(byte[] codewords)
    {
        var bit = 0;
        for (var right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var step = 0; step < Size; step++)
            {
                var upward = ((right + 1) & 2) == 0;
                var y = upward ? Size - 1 - step : step;
                for (var x = right; x >= right - 1; x--)
                {
                    var index = (y * Size) + x;
                    if (_reserved[index] || bit >= codewords.Length * 8) continue;
                    _dark[index] = ((codewords[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                    bit++;
                }
            }
        }
    }

    // -------------------------------------------------------------- MASQUE

    private void ApplyBestMask()
    {
        var (best, lowest) = (0, int.MaxValue);
        for (var mask = 0; mask < 8; mask++)
        {
            ToggleMask(mask);
            DrawFormat(mask);
            var penalty = Penalty();
            if (penalty < lowest) (best, lowest) = (mask, penalty);
            ToggleMask(mask);
        }

        ToggleMask(best);
        DrawFormat(best);
    }

    private void ToggleMask(int mask)
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var inverted = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => ((x / 3) + (y / 2)) % 2 == 0,
                    5 => (x * y % 2) + (x * y % 3) == 0,
                    6 => ((x * y % 2) + (x * y % 3)) % 2 == 0,
                    _ => (((x + y) % 2) + (x * y % 3)) % 2 == 0,
                };
                var index = (y * Size) + x;
                if (inverted && !_reserved[index]) _dark[index] = !_dark[index];
            }
        }
    }

    /// <summary>Note de lisibilité de la norme : plus elle est basse, plus le code se lit facilement.</summary>
    private int Penalty()
    {
        var score = 0;
        var darkCount = 0;
        for (var line = 0; line < Size; line++)
        {
            score += LinePenalty(line, horizontal: true) + LinePenalty(line, horizontal: false);
            for (var x = 0; x < Size; x++)
            {
                var dark = this[x, line];
                if (dark) darkCount++;
                if (x + 1 < Size && line + 1 < Size
                    && dark == this[x + 1, line] && dark == this[x, line + 1] && dark == this[x + 1, line + 1])
                {
                    score += 3;
                }
            }
        }

        return score + (Math.Abs((darkCount * 100 / (Size * Size)) - 50) / 5 * 10);
    }

    private int LinePenalty(int line, bool horizontal)
    {
        var score = 0;
        var run = 0;
        var previous = false;
        var window = 0;
        for (var i = 0; i < Size; i++)
        {
            var dark = horizontal ? this[i, line] : this[line, i];
            run = i > 0 && dark == previous ? run + 1 : 1;
            previous = dark;
            if (run == 5) score += 3;
            else if (run > 5) score++;

            // Motif 1011101 bordé de quatre modules clairs : il ressemble à un repère d'angle.
            window = ((window << 1) | (dark ? 1 : 0)) & 0x7FF;
            if (i >= 10 && window is 0x05D or 0x5D0) score += 40;
        }

        return score;
    }

    private void Reserve(int x, int y, bool dark)
    {
        var index = (y * Size) + x;
        _dark[index] = dark;
        _reserved[index] = true;
    }
}
