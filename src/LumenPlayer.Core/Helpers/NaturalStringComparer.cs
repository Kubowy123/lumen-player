namespace LumenPlayer.Core.Helpers;

/// <summary>Sortowanie „naturalne” (plik2 przed plik10).</summary>
public sealed class NaturalStringComparer : IComparer<string>
{
    public static NaturalStringComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        var i = 0;
        var j = 0;
        while (i < x.Length && j < y.Length)
        {
            var cx = x[i];
            var cy = y[j];

            if (char.IsDigit(cx) && char.IsDigit(cy))
            {
                var startX = i;
                var startY = j;
                while (i < x.Length && char.IsDigit(x[i])) i++;
                while (j < y.Length && char.IsDigit(y[j])) j++;

                var numX = x.AsSpan(startX, i - startX).TrimStart('0');
                var numY = y.AsSpan(startY, j - startY).TrimStart('0');
                var lengthCompare = numX.Length.CompareTo(numY.Length);
                if (lengthCompare != 0)
                {
                    return lengthCompare;
                }

                var numberCompare = numX.SequenceCompareTo(numY);
                if (numberCompare != 0)
                {
                    return numberCompare;
                }

                continue;
            }

            var comparison = char.ToUpperInvariant(cx).CompareTo(char.ToUpperInvariant(cy));
            if (comparison != 0)
            {
                return comparison;
            }

            i++;
            j++;
        }

        return (x.Length - i).CompareTo(y.Length - j);
    }
}
