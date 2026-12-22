using Palisadnik.Motion.Data;
using Xunit;

namespace Palisadnik.Tests;

public class LettersTests
{
    private static readonly Letters All = Letters.Current;

    public static TheoryData<string> Names() =>
        ["Палисадник", "Handy Garden", "Ромашка", "Стенограф", "Ирис", "Подсолнух", "Амарант", "Пассифлора", "Помидор", "Первоцвет"];

    [Fact]
    public void EveryLetterAndSignIsDrawn()
    {
        const string need = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?–-·«»()/+";
        foreach (var letter in need) Assert.NotEmpty(All.Get(letter).Lines);
        Assert.All(All.Same, pair => Assert.True(All.Glyphs.ContainsKey(pair.Value) && !All.Glyphs.ContainsKey(pair.Key), pair.Key));
        Assert.All(All.Kerning, pair => Assert.All(pair.First + pair.Second, c => Assert.True(All.Glyphs.ContainsKey(c.ToString()), $"{c}")));
    }

    [Fact]
    public void FiguresHaveOneWidth() =>
        Assert.All("0123456789", c => Assert.Equal(All.Get('0').Width + All.Get('0').Sides.Sum(), All.Get(c).Width + All.Get(c).Sides.Sum(), .05));

    [Fact]
    public void StrokesOfALetterNeverTouch()
    {
        foreach (var (name, letter) in All.Glyphs)
        {
            var strokes = letter.Strokes().Select(Points).ToArray();
            for (var i = 0; i < strokes.Length; i++)
                for (var k = 0; k < i; k++)
                    Assert.True(Closest(strokes[i], strokes[k]) >= All.Gap - .06, $"«{name}»: штрихи {k} и {i} ближе, чем {All.Gap}");
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void LettersOfANameStandApart(string name)
    {
        foreach (var (a, b) in name.Zip(name.Skip(1)).Where(pair => pair.First != ' ' && pair.Second != ' ')) Apart(a, b);
    }

    [Fact]
    public void KerningDoesNotPushLettersTogether()
    {
        foreach (var pair in All.Kerning)
            foreach (var second in pair.Second) Apart(pair.First[0], second);
    }

    private static void Apart(char a, char b)
    {
        var (lines, first) = (All.Word($"{a}{b}").Lines, All.Get(a).Lines.Length);
        Assert.True(Closest(Points(lines.Take(first)), Points(lines.Skip(first))) >= All.Gap, $"«{a}{b}»");
    }

    [Theory, MemberData(nameof(Names))]
    public void AFlowerCanBecomeAName(string name)
    {
        var word = All.Word(name);
        Assert.InRange(word.Fewest, 1, 49);
        foreach (var flower in Flower.All)
        {
            var (from, to) = (flower.Rays(48), word.Rays(49));
            Assert.Equal(from.Length, to.Length);
            Assert.All(to, ray => Assert.True(double.IsFinite(ray.X + ray.Y + ray.Angle + ray.Half + ray.Bend) && Math.Abs(ray.X) <= word.Length / 2));
        }
    }

    [Fact]
    public void AHeroIsOneRay()
    {
        var word = All.Word("Ирис", (2, 2));
        Assert.Single(word.Whole(), ray => ray.Hero);
        Assert.Single(word.Rays(49), ray => ray.Hero);
        Assert.DoesNotContain(All.Word("Ирис").Whole(), ray => ray.Hero);
        Assert.Throws<ArgumentException>(() => All.Word("Ирис", (1, 1))); // The bowl of р is several lines.
        Assert.Throws<ArgumentException>(() => All.Word("Ирис", (9, 0)));
        Assert.Contains("ω", Assert.Throws<KeyNotFoundException>(() => All.Word("ω")).Message);
    }

    private static (double X, double Y)[] Points(IEnumerable<RayLine> lines) => lines.SelectMany(line => Enumerable.Range(0, 41).Select(i =>
    {
        var (p, t) = (line.Points, i / 40.0);
        double At(int k) => p.Length == 2 ? p[0][k] + (p[1][k] - p[0][k]) * t
            : (1 - t) * (1 - t) * p[0][k] + 2 * t * (1 - t) * p[1][k] + t * t * p[2][k];
        return (At(0), At(1));
    })).ToArray();

    private static double Closest((double X, double Y)[] a, (double X, double Y)[] b) =>
        a.Min(p => b.Min(q => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y))));
}
