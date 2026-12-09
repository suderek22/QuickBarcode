using System;
using System.Collections.Generic;

internal static class Code128
{
    internal static readonly string[] Patterns = (
        "212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 " +
        "221312 231212 112232 122132 122231 113222 123122 123221 223211 221132 " +
        "221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 " +
        "212123 212321 232121 111323 131123 131321 112313 132113 132311 211313 " +
        "231113 231311 112133 112331 132131 113123 113321 133121 313121 211331 " +
        "231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 " +
        "314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 " +
        "112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 " +
        "111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 " +
        "214121 412121 111143 111341 131141 114113 114311 411113 411311 113141 " +
        "114131 311141 411131 211412 211214 211232 2331112").Split(' ');

    internal static List<int> Encode(string value)
    {
        if (String.IsNullOrEmpty(value)) throw new ArgumentException("Select or copy some text.");
        foreach (char character in value)
            if (character > 127) throw new ArgumentException("Code 128 requires ASCII text.");

        bool useA = value[0] < 32;
        // Set C packs an all-numeric value into two digits per symbol.
        bool useC = value.Length % 2 == 0 && value.Length >= 4 &&
            Array.TrueForAll(value.ToCharArray(), c => c >= '0' && c <= '9');
        var symbols = new List<int> { useC ? 105 : useA ? 103 : 104 };
        for (int i = 0; i < value.Length; i++)
        {
            char character = value[i];
            if (useC)
            {
                symbols.Add((character - '0') * 10 + value[++i] - '0');
                continue;
            }

            if ((character < 32 && !useA) || (character == 127 && useA))
            {
                // SHIFT changes sets for this character only.
                symbols.Add(98);
            }
            symbols.Add(character < 32 ? character + 64 : character - 32);
        }

        int checksum = symbols[0];
        for (int i = 1; i < symbols.Count; i++)
            checksum = (checksum + (i % 103) * symbols[i]) % 103;
        symbols.Add(checksum);
        symbols.Add(106);
        return symbols;
    }
}
