using System.Security.Cryptography;
using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using PicMill.Core.Output;
using PicMill.Core.Sources;
using SkiaSharp;
using Xunit;

namespace PicMill.Core.Tests;

public class OutputTests : WorkspaceTest
{
    [Fact]
    public async Task 어떤_설정에서도_원본이_바뀌지_않는다()
    {
        var paths = new List<string>();
        foreach (var name in new[] { "a.png", "b.jpg", "c.webp", "A 원본.png" })
        {
            using var image = Solid(SKColors.Green);
            paths.Add(Save(name, image, name[^3..] switch { "jpg" => SKEncodedImageFormat.Jpeg, "ebp" => SKEncodedImageFormat.Webp, _ => SKEncodedImageFormat.Png }));
        }
        paths.Add(Path.Combine(Root, "d.pdf"));
        File.Copy(Fixture("korean-malgun.pdf"), paths[^1]);
        string Hash() => string.Join("|", paths.Select(p => $"{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))} {File.GetLastWriteTimeUtc(p):O}"));
        var before = Hash();
        var runs = 0;

        foreach (var format in Enum.GetValues<ImageFormat>())
        foreach (var existing in Enum.GetValues<ExistingFile>())
        foreach (var directory in new[] { null, Root, Output })
        foreach (var template in new[] { "{name}", "a", "b.jpg", "../a", "{number}" })
        {
            await Run(Options(format, new() { Directory = directory, NameTemplate = template, ExistingFile = existing }), [.. paths]);
            runs++;
        }

        Assert.Equal(90, runs);
        Assert.Equal(before, Hash());
    }

    [Fact]
    public async Task 같은_이름이_있으면_번호를_붙인다()
    {
        var input = SaveColor("a.png", SKColors.Red);
        var options = Options();
        for (var i = 0; i < 3; i++) await RunOne(options, input);
        Assert.Equal(["a (2).png", "a (3).png", "a.png"], OutputNames());
    }

    [Fact]
    public async Task 같은_이름이_있으면_건너뛸_수_있다()
    {
        var options = Options(output: new() { Directory = Output, ExistingFile = ExistingFile.Skip });
        await RunOne(options, SaveColor("a.png", SKColors.Red));
        var before = await File.ReadAllBytesAsync(Path.Combine(Output, "a.png"), Token);

        var results = await Run(options, SaveColor("a.png", SKColors.Blue), SaveColor("b.png", SKColors.Blue));

        Assert.Equal([ItemStatus.Skipped, ItemStatus.Succeeded], results.Select(r => r.Status));
        Assert.Equal(before, await File.ReadAllBytesAsync(Path.Combine(Output, "a.png"), Token));
        Assert.Equal(["a.png", "b.png"], OutputNames());
    }

    [Fact]
    public async Task 건너뛰기를_골라도_한_번에_넣은_파일끼리는_번호를_붙여_모두_저장한다()
    {
        using var image = Solid(SKColors.Red);
        var results = await Run(
            Options(ImageFormat.Webp, new() { Directory = Output, ExistingFile = ExistingFile.Skip }),
            Save("a.png", image), Save("a.jpg", image, SKEncodedImageFormat.Jpeg), Save("x/A.png", image));

        Assert.All(results, r => Assert.Equal(ItemStatus.Succeeded, r.Status));
        Assert.Equal(3, OutputNames().Length);
    }

    [Fact]
    public async Task 하위_폴더_구조를_유지하거나_한곳에_모은다()
    {
        SaveColor("사진/1월/a.png", SKColors.Red);
        SaveColor("사진/1월/여행/a.png", SKColors.Red);
        SaveColor("사진/b.png", SKColors.Red);
        await File.WriteAllTextAsync(Path.Combine(Root, "사진", "메모.txt"), "", Token);
        var readers = SourceReaders.Create(new());
        var files = FileCollector.Collect([Path.Combine(Root, "사진"), Path.Combine(Root, "사진", "b.png")], readers, Token);
        Assert.Equal((3, 1, 0), (files.Items.Count, files.Unsupported, files.Unreadable));

        await JobRunner.RunAsync(files.Items, Options(), cancellation: Token);
        Assert.Equal(["사진/1월/a.png", "사진/1월/여행/a.png", "사진/b.png"], OutputNames());

        Directory.Delete(Output, true);
        await JobRunner.RunAsync(files.Items, Options(output: new() { Directory = Output, KeepFolders = false }), cancellation: Token);
        Assert.Equal(["a (2).png", "a.png", "b.png"], OutputNames());
    }

    [Fact]
    public void 순번은_사람이_읽는_순서를_따른다()
    {
        foreach (var name in new[] { "사진 10.png", "사진 2.png", "사진 1.png" }) SaveColor("폴더/" + name, SKColors.Red);
        var files = FileCollector.Collect([Path.Combine(Root, "폴더")], SourceReaders.Create(new()), Token);
        Assert.Equal(["사진 1.png", "사진 2.png", "사진 10.png"], files.Items.Select(i => Path.GetFileName(i.Path)));
    }

    [Fact]
    public void 링크로_된_폴더를_끝없이_따라가지_않는다()
    {
        if (OperatingSystem.IsWindows()) Assert.Skip("Windows는 링크를 만들 때 관리자 권한이 필요하다");
        SaveColor("폴더/a.png", SKColors.Red);
        Directory.CreateSymbolicLink(Path.Combine(Root, "폴더", "반복"), Path.Combine(Root, "폴더"));
        Assert.Single(FileCollector.Collect([Path.Combine(Root, "폴더")], SourceReaders.Create(new()), Token).Items);
    }

    [Theory]
    [InlineData("{name}", 1, 1, "문서")]
    [InlineData("{name}", 3, 120, "문서_003")]
    [InlineData("{name}-{page}쪽", 3, 12, "문서-03쪽")]
    [InlineData("{number}_{name}", 1, 1, "007_문서")]
    [InlineData("{NAME}_{number}_{page}", 2, 5, "문서_007_2")]
    [InlineData("a/b:c*?", 1, 1, "a_b_c__")]
    [InlineData("../{name}", 1, 1, ".._문서")]
    [InlineData("  .. ", 1, 1, "image")]
    [InlineData("", 1, 1, "image")]
    [InlineData("con", 1, 1, "_con")]
    [InlineData("com1.a", 1, 1, "_com1.a")]
    [InlineData("{모름}", 1, 1, "{모름}")]
    public void 이름_규칙(string template, int page, int pageCount, string expected) =>
        Assert.Equal(expected, NameTemplate.Format(template, "문서", page, pageCount, 7, 500));

    [Fact]
    public void 원래_이름에_있는_글자는_규칙으로_보지_않는다() =>
        Assert.Equal("{page}_1", NameTemplate.Format("{name}_{page}", "{page}", 1, 5, 1, 1));

    [Fact]
    public void 이름이_길어도_쪽_번호가_남는다()
    {
        var name = NameTemplate.Format("{name}", new string('가', 300), 12, 100, 1, 1);
        Assert.EndsWith("가_012", name);
        Assert.True(name.Length < 220);
    }
}
