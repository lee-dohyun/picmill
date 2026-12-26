using System.Diagnostics;
using PDFtoImage;
using RapidOcrNet;
using SkiaSharp;

namespace PicMill.Core;

public sealed record CheckResult(string Name, bool Passed, long Milliseconds, string Detail);

/// <summary>고른 라이브러리가 지금 PC에서 함께 동작하는지 확인한다. 실제 변환 기능은 아니다.</summary>
public static class LibraryCheck
{
    public const int PageCount = 20;

    public static readonly IReadOnlyList<string> Lines =
    [
        "윈도우에서 여러 파일을 한 번에 바꿉니다",
        "문서 번호 2026-1226 합계 128,500원",
        "서울특별시 종로구 세종대로 175",
        "Batch convert PDF to PNG and JPG",
    ];

    public static IReadOnlyList<CheckResult> Run(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var pdf = Path.Combine(outputDirectory, "sample.pdf");
        var page = Path.Combine(outputDirectory, "page-1.png");

        return
        [
            Measure("PDF 만들기", () => CreatePdf(pdf)),
            Measure($"PDF {PageCount}쪽을 200DPI PNG로 변환", () => RenderPdf(pdf, outputDirectory)),
            Measure("자르기, 크기 조정, JPG 저장", () => CropAndResize(page, Path.Combine(outputDirectory, "cropped.jpg"))),
            Measure("한국어·영어 글자 추출", () => ReadText(page)),
        ];
    }

    public static CheckResult Measure(string name, Func<string> action)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var detail = action();
            return new(name, true, watch.ElapsedMilliseconds, detail);
        }
        catch (Exception e)
        {
            return new(name, false, watch.ElapsedMilliseconds, e.ToString());
        }
    }

    private static string CreatePdf(string path)
    {
        using var typeface = SKFontManager.Default.MatchCharacter('한')
            ?? throw new InvalidOperationException("이 PC에 한글 글꼴이 없습니다.");
        using var stream = File.Create(path);
        using var document = SKDocument.CreatePdf(stream);
        using var font = new SKFont(typeface, 18);
        using var paint = new SKPaint { Color = SKColors.Black };
        for (var p = 0; p < PageCount; p++)
        {
            var canvas = document.BeginPage(595, 842);
            for (var i = 0; i < Lines.Count; i++)
            {
                canvas.DrawText(Lines[i], 60, 100 + i * 60, SKTextAlign.Left, font, paint);
            }
            document.EndPage();
        }
        document.Close();
        return typeface.FamilyName;
    }

    private static string RenderPdf(string pdf, string directory)
    {
        using var stream = File.OpenRead(pdf);
        var count = 0;
        var size = "";
#pragma warning disable CA1416 // 지원하는 운영체제(Windows, Linux)에서만 실행한다
        foreach (var bitmap in Conversion.ToImages(stream, options: new(Dpi: 200)))
#pragma warning restore CA1416
        {
            using (bitmap)
            {
                size = $"{bitmap.Width}x{bitmap.Height}";
                using var output = File.Create(Path.Combine(directory, $"page-{++count}.png"));
                Require(bitmap.Encode(output, SKEncodedImageFormat.Png, 100), "PNG 저장 실패");
            }
        }
        Require(count == PageCount, $"{PageCount}쪽 중 {count}쪽만 변환됨");
        return $"{count}쪽, {size}";
    }

    private static string CropAndResize(string source, string target)
    {
        using var bitmap = SKBitmap.Decode(source);
        using var cropped = new SKBitmap();
        Require(bitmap.ExtractSubset(cropped, new SKRectI(100, 200, 1300, 1000)), "자르기 실패");
        using var resized = cropped.Resize(new SKImageInfo(600, 400), new SKSamplingOptions(SKCubicResampler.Mitchell));
        using (var output = File.Create(target))
        {
            Require(resized.Encode(output, SKEncodedImageFormat.Jpeg, 90), "JPG 저장 실패");
        }
        using var saved = SKBitmap.Decode(target);
        Require(saved is { Width: 600, Height: 400 }, "저장한 크기가 다름");
        return "1200x800 → 600x400";
    }

    private static string ReadText(string image)
    {
        using var bitmap = SKBitmap.Decode(image);
        var text = Recognize(bitmap);
        var found = Lines.Count(text.Contains);
        // 정확도 기준은 이슈 #17에서 정한다. 여기서는 한국어 모델이 읽히는지만 본다.
        Require(text.Contains(Lines[2]), $"한국어를 읽지 못함: {text}");
        return $"{Lines.Count}줄 중 {found}줄 일치: {text.ReplaceLineEndings(" / ")}";
    }

    /// <summary>이미지에서 글자를 읽는다. 정식 기능은 v0.3에서 만든다.</summary>
    internal static string Recognize(SKBitmap bitmap)
    {
        var models = Path.Combine(AppContext.BaseDirectory, "models");
        using var ocr = new RapidOcr();
        ocr.InitModels(
            Path.Combine(models, "v5", "ch_PP-OCRv5_mobile_det.onnx"),
            Path.Combine(models, "v5", "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"),
            Path.Combine(models, "korean", "korean_PP-OCRv5_rec_mobile.onnx"),
            Path.Combine(models, "korean", "ppocrv5_korean_dict.txt"));
        return ocr.Detect(bitmap, RapidOcrOptions.Default).StrRes;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
