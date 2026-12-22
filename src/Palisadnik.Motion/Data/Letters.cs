namespace Palisadnik.Motion.Data;

/// <summary>A letter drawn with lines from its left edge. Lines that go on from each other's ends are one stroke.</summary>
public sealed record Letter
{
    public required double Width { get; init; }

    /// <summary>Free room at the left and at the right.</summary>
    public required double[] Sides { get; init; }

    public required RayLine[] Lines { get; init; }

    public IReadOnlyList<IReadOnlyList<RayLine>> Strokes()
    {
        var strokes = new List<List<RayLine>>();
        foreach (var line in Lines)
            if (strokes.Count > 0 && strokes[^1][^1].Points[^1].SequenceEqual(line.Points[0])) strokes[^1].Add(line);
            else strokes.Add([line]);
        return strokes;
    }
}

public sealed record LetterPair
{
    public required string First { get; init; }
    public required string Second { get; init; }
    public required double By { get; init; }
}

/// <summary>A name as a drawing: 0,0 is its center, 1 is half the height of a capital, Length is measured the same way.</summary>
public sealed record RayWord(IReadOnlyList<RayLine> Lines, RayBox Box, double Width, double Length)
{
    /// <summary>The fewest rays the name can be put together of.</summary>
    public int Fewest => RayLines.Fewest(Lines);

    /// <summary>One ray for a line, letter by letter: to draw the name as it stands.</summary>
    public DataRay[] Whole() => RayLines.Whole(Lines, Box, Width);

    /// <summary>As many rays as a flower has with its stem, in the same order: to turn one into the other.</summary>
    public DataRay[] Rays(int count) => RayLines.Cut(Lines, Box, Width, count);
}

/// <summary>Letters of rays for the names of programs, data/letters.json. The font Palisadnik Rays is made of the same lines.</summary>
public sealed record Letters
{
    public static Letters Current { get; } = DataFiles.Read<Letters>("letters.json");

    public required string Family { get; init; }
    public required string Version { get; init; }
    public required double Stroke { get; init; }

    /// <summary>Between the middles of two strokes, where they come the closest.</summary>
    public required double Gap { get; init; }

    public required double Space { get; init; }
    public required double Cap { get; init; }
    public required double Small { get; init; }
    public required double Base { get; init; }
    public required double Below { get; init; }
    public required IReadOnlyDictionary<string, Letter> Glyphs { get; init; }

    /// <summary>Letters that look like another one: Latin a is Russian а.</summary>
    public required IReadOnlyDictionary<string, string> Same { get; init; }

    /// <summary>First and Second name drawn letters, so a pair works for both alphabets.</summary>
    public required IReadOnlyList<LetterPair> Kerning { get; init; }

    public Letter Get(char letter) => Glyphs.GetValueOrDefault(Drawn(letter))
        ?? throw new KeyNotFoundException($"data/letters.json: нет буквы «{letter}»");

    /// <param name="hero">The number of a letter in the text and of a stroke in it, both from 0. The stroke must be one line: a hero is never cut.</param>
    public RayWord Word(string text, (int Letter, int Stroke)? hero = null)
    {
        var lines = new List<RayLine>();
        var x = 0.0;
        string? before = null;
        var found = hero is null;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ') { x += Space; before = null; continue; }
            var (letter, own) = (Get(text[i]), Drawn(text[i]));
            x += (Kerning.FirstOrDefault(pair => pair.First == before && pair.Second.Contains(own, StringComparison.Ordinal))?.By ?? 0) + letter.Sides[0];
            var strokes = letter.Strokes();
            for (var k = 0; k < strokes.Count; k++)
            {
                var chosen = hero == (i, k);
                if (chosen && strokes[k].Count > 1) throw new ArgumentException($"«{text[i]}»: штрих {k} из нескольких линий, герой – одна", nameof(hero));
                found |= chosen;
                lines.AddRange(strokes[k].Select(line => new RayLine { Points = line.Points.Select(p => new[] { p[0] + x, p[1] }).ToArray(), Hero = chosen }));
            }
            x += letter.Width + letter.Sides[1];
            before = own;
        }
        if (!found) throw new ArgumentException($"В «{text}» нет буквы или штриха {hero}", nameof(hero));
        var half = (Base - Cap + Stroke) / 2;
        return new(lines, new() { Center = [x / 2, (Cap + Base) / 2], Radius = half }, Stroke, x / half);
    }

    private string Drawn(char letter) => Same.GetValueOrDefault(letter.ToString(), letter.ToString());
}
