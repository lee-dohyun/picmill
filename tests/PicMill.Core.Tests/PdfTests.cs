using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using PicMill.Core.Sources;
using SkiaSharp;
using Xunit;

namespace PicMill.Core.Tests;

public class PdfTests : WorkspaceTest
{
    [Theory]
    [InlineData("", "1,2,3,4,5,6,7,8,9,10")]
    [InlineData(" 1-3, 5 ", "1,2,3,5")]
    [InlineData("8-", "8,9,10")]
    [InlineData("-2", "1,2")]
    [InlineData("2~3,3,1", "1,2,3")]
    [InlineData("9-20", "9,10")]
    [InlineData("11", "")]
    public void 쪽_범위를_읽는다(string text, string expected)
    {
        Assert.True(PageRange.TryParse(text, out var range));
        Assert.Equal(expected, string.Join(",", range.Select(10)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("a")]
    [InlineData("3-1")]
    [InlineData("-")]
    [InlineData("1,,2")]
    [InlineData("1-2-3")]
    [InlineData("99999999999")]
    public void 잘못된_쪽_범위를_알려_준다(string text) => Assert.False(PageRange.TryParse(text, out _));

    [Fact]
    public async Task 고른_쪽만_고른_해상도와_형식으로_저장한다()
    {
        var pdf = CreatePdf("문서.pdf", 12);
        Assert.True(PageRange.TryParse("2-3, 12", out var pages));

        foreach (var (format, magic) in new[] { (ImageFormat.Png, "PNG"), (ImageFormat.Jpeg, "JFIF"), (ImageFormat.Webp, "WEBP") })
        {
            var result = Assert.Single(await Run(Options(format, pdf: new() { Dpi = 144, Pages = pages }), pdf));
            Assert.Equal(["문서_02", "문서_03", "문서_12"], result.Outputs.Select(Path.GetFileNameWithoutExtension));
            foreach (var output in result.Outputs)
            {
                var head = System.Text.Encoding.Latin1.GetString(await File.ReadAllBytesAsync(output, Token), 0, 16);
                Assert.Contains(magic, head);
                using var image = SKBitmap.Decode(output);
                Assert.Equal((400, 200), (image.Width, image.Height));
                AssertColor(SKColors.White, image.GetPixel(399, 199));
            }
        }
    }

    [Fact]
    public async Task 품질을_낮추면_파일이_작아진다()
    {
        var pdf = CreatePdf("a.pdf", 1);
        long Size(int quality, ImageFormat format)
        {
            var output = RunOne(Options() with { Encoder = new ImageEncoder(new(format, quality)) }, pdf).Result;
            return new FileInfo(output).Length;
        }
        Assert.True(Size(30, ImageFormat.Jpeg) < Size(95, ImageFormat.Jpeg));
        Assert.True(Size(30, ImageFormat.Webp) < Size(95, ImageFormat.Webp));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task 없는_쪽만_고르면_이유를_알려_준다()
    {
        Assert.True(PageRange.TryParse("5-", out var pages));
        var result = Assert.Single(await Run(Options(pdf: new() { Pages = pages }), CreatePdf("a.pdf", 3)));
        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Contains("3쪽까지", result.Message);
    }

    [Fact]
    public async Task 암호가_틀리면_다시_묻고_맞으면_같은_암호를_또_묻지_않는다()
    {
        string[] files = [Path.Combine(Root, "1.pdf"), Path.Combine(Root, "2.pdf"), Path.Combine(Root, "3.pdf")];
        foreach (var f in files) File.Copy(Fixture("password.pdf"), f);
        var asked = new List<PasswordRequest>();
        var answers = new Queue<string>(["틀림", "1234"]);

        var results = await Run(Options(pdf: new()
        {
            AskPassword = (request, _) =>
            {
                asked.Add(request);
                return Task.FromResult<string?>(answers.Dequeue());
            },
        }), files);

        Assert.All(results, r => Assert.True(r.Status == ItemStatus.Succeeded, r.Message));
        Assert.Equal([false, true], asked.Select(a => a.WasWrong));
        Assert.Equal(6, OutputNames().Length);
    }

    [Fact]
    public async Task 한글_암호로도_열린다()
    {
        var result = Assert.Single(await Run(
            Options(pdf: new() { AskPassword = (_, _) => Task.FromResult<string?>("비밀번호") }), Fixture("password-korean.pdf")));
        Assert.True(result.Status == ItemStatus.Succeeded, result.Message);
    }

    [Fact]
    public async Task 암호를_모르면_그_파일만_실패한다()
    {
        var results = await Run(
            Options(pdf: new() { AskPassword = (r, _) => Task.FromResult(r.WasWrong ? null : "틀림") }),
            Fixture("password.pdf"), CreatePdf("a.pdf", 1));
        Assert.Equal([ItemStatus.Failed, ItemStatus.Succeeded], results.Select(r => r.Status));
        Assert.Equal("암호가 맞지 않아 건너뛰었습니다.", results[0].Message);

        var silent = Assert.Single(await Run(Options(), Fixture("password.pdf")));
        Assert.Equal("암호가 필요한 PDF입니다.", silent.Message);
    }

    /// <summary>깨진 글자는 네모나 빈칸이라 글자 추출로 읽히지 않는다.</summary>
    [Theory]
    [InlineData("korean-malgun.pdf")]
    [InlineData("korean-gulim.pdf")]
    public async Task 한국어_글꼴이_들어_있지_않아도_글자가_깨지지_않는다(string name)
    {
        // 글꼴을 대신 찾아 주는 기능이 운영체제마다 다르다. Linux에서는 한글이 빈칸으로 나온다.
        if (!OperatingSystem.IsWindows()) Assert.Skip("Windows에서만 확인한다");
        var output = await RunOne(Options(), Fixture(name));
        Keep(output, name);
        using var image = SKBitmap.Decode(output);
        var text = LibraryCheck.Recognize(image);
        Log(text);
        Assert.Contains("한국어문서번호2026", text.Replace(" ", ""));
    }

    [Fact]
    public async Task 여러_PDF를_동시에_처리해도_내용이_섞이지_않는다()
    {
        SKColor[] colors = [SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Black, SKColors.Yellow, SKColors.Cyan];
        var files = colors.Select((c, i) => CreatePdf($"{i}.pdf", 8, color: c)).ToArray();
        var results = await Run(Options() with { Parallelism = 4 }, files);
        for (var i = 0; i < colors.Length; i++)
        {
            Assert.Equal(8, results[i].Outputs.Count);
            foreach (var output in results[i].Outputs)
            {
                using var image = SKBitmap.Decode(output);
                AssertColor(colors[i], image.GetPixel(30, 30));
            }
        }
    }

    [Fact]
    public async Task 너무_큰_쪽은_해상도를_낮추라고_알려_준다()
    {
        var pdf = CreatePdf("도면.pdf", 1, 5000, 5000);
        var result = Assert.Single(await Run(Options(pdf: new() { Dpi = 600 }), pdf));
        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Contains("해상도(DPI)를 낮추세요", result.Message);
    }

    private static void Keep(string output, string name)
    {
        if (Environment.GetEnvironmentVariable("PICMILL_SCREENSHOTS") is not { } directory) return;
        Directory.CreateDirectory(directory);
        File.Copy(output, Path.Combine(directory, Path.ChangeExtension(name, ".png")), true);
    }
}
