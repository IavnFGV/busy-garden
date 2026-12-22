using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Palisadnik.Gallery;
using Palisadnik.Motion;
using Xunit;

namespace Palisadnik.Wpf.Tests;

[Collection("Animations")] // They switch the animation of the whole program.
public sealed class BirdhouseTests
{
    [Fact]
    public Task GuestsMoveUnderTheMouseAndComeBack() => Ui.Run(async () =>
    {
        var (user, system) = (Animations.User, RayMotion.Current.System);
        var sign = new BirdhouseSign { Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = Ui.Hidden(new Window { Content = sign });
        try
        {
            Animations.User = RayMotion.Current.System = true;
            await Ui.Settle();
            var rest = Picture(sign);
            Assert.False(sign.IsAnimating);
            Assert.Contains(rest, value => value != 0);

            sign.Hover(true);
            Assert.True(sign.IsAnimating);
            await Until(() => sign.Frames > 15);
            Assert.NotEqual(rest, Picture(sign));

            sign.Hover(false);
            await Until(() => !sign.IsAnimating);
            await Ui.Settle();
            Assert.Equal(rest, Picture(sign));

            Animations.User = false;
            sign.Hover(true);
            Assert.False(sign.IsAnimating);
            await Ui.Settle();
            Assert.Equal(rest, Picture(sign));
        }
        finally
        {
            window.Close();
            (Animations.User, RayMotion.Current.System) = (user, system);
        }
    });

    [Fact]
    public Task NamesTurnIntoTheHouseAndBack() => Ui.Run(async () =>
    {
        var (user, system) = (Animations.User, RayMotion.Current.System);
        try
        {
            Animations.User = RayMotion.Current.System = true;
            foreach (var (text, hero) in BirdhouseName.Names)
            {
                var name = new BirdhouseName(text, hero) { Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                var window = Ui.Hidden(new Window { Content = name });
                await Ui.Settle();
                var word = Picture(name);
                name.Turn();
                Assert.True(name.Folded && name.IsAnimating);
                await Until(() => !name.IsAnimating);
                await Ui.Settle();
                Assert.NotEqual(word, Picture(name));
                name.Turn();
                await Until(() => !name.IsAnimating);
                await Ui.Settle();
                Assert.Equal(word, Picture(name));
                window.Close();
            }
        }
        finally { (Animations.User, RayMotion.Current.System) = (user, system); }
    });

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 500 && !done(); i++) await Task.Delay(20);
        Assert.True(done());
    }

    private static byte[] Picture(FrameworkElement sign)
    {
        sign.UpdateLayout();
        var bitmap = new RenderTargetBitmap(72, 72, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(sign);
        var pixels = new byte[72 * 72 * 4];
        bitmap.CopyPixels(pixels, 72 * 4, 0);
        return pixels;
    }
}
