using System.Reflection;
using Xunit;

namespace BusyGarden.Tests;

public class LayerTests
{
    // Motion and Support are for every system: nothing of Windows gets into them.
    [Theory]
    [InlineData("BusyGarden.Motion")]
    [InlineData("BusyGarden.Support")]
    public void PortableLayersDoNotKnowWindows(string name)
    {
        string[] windows = ["PresentationCore", "PresentationFramework", "WindowsBase", "System.Windows.Forms", "System.Drawing.Common"];
        Assert.DoesNotContain(Assembly.Load(name).GetReferencedAssemblies(), item => windows.Contains(item.Name));
    }
}
