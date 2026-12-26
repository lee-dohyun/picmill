using PicMill.Core;
using Xunit;

namespace PicMill.Core.Tests;

public class LibraryCheckTests
{
    [Fact]
    public void 고른_라이브러리가_함께_동작한다()
    {
        var directory = Directory.CreateTempSubdirectory("picmill-").FullName;
        try
        {
            var results = LibraryCheck.Run(directory);
            foreach (var r in results) TestContext.Current.TestOutputHelper?.WriteLine($"{r.Name}: {r.Milliseconds}ms {r.Detail}");
            Assert.All(results, r => Assert.True(r.Passed, $"{r.Name}: {r.Detail}"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void 엔진은_화면_라이브러리를_참조하지_않는다()
    {
        var references = typeof(LibraryCheck).Assembly.GetReferencedAssemblies().Select(a => a.Name!);
        Assert.DoesNotContain(references, n => n.StartsWith("Avalonia") || n == "PicMill");
    }
}
