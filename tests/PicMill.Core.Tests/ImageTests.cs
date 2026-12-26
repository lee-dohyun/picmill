using BitMiracle.LibTiff.Classic;
using PicMill.Core.Imaging;
using PicMill.Core.Jobs;
using SkiaSharp;
using Xunit;

namespace PicMill.Core.Tests;

public class ImageTests : WorkspaceTest
{
    [Fact]
    public async Task 지원하는_형식을_모두_읽는다()
    {
        var color = new SKColor(40, 120, 200);
        using var image = Solid(color, 32, 16);
        var bmp = Path.Combine(Root, "a.bmp");
        await File.WriteAllBytesAsync(bmp, Bmp(32, 16, color), Token);
        string[] files =
        [
            Save("a.png", image), Save("b.jpg", image, SKEncodedImageFormat.Jpeg), Save("c.webp", image, SKEncodedImageFormat.Webp),
            bmp, WriteTiff("d.tif", 32, 16, (_, _) => color),
        ];
        foreach (var format in Enum.GetValues<ImageFormat>())
        {
            foreach (var file in files)
            {
                using var result = SKBitmap.Decode(await RunOne(Options(format), file));
                Assert.Equal((32, 16), (result.Width, result.Height));
                AssertColor(color, result.GetPixel(16, 8), 4);
            }
        }
    }

    [Fact]
    public async Task 움직이는_GIF는_첫_장면을_저장하고_알려_준다()
    {
        var result = Assert.Single(await Run(Options(), Fixture("animated.gif")));
        Assert.Equal(ItemStatus.Succeeded, result.Status);
        Assert.Contains("첫 장면만", result.Message);
        using var image = SKBitmap.Decode(Assert.Single(result.Outputs));
        AssertColor(SKColors.Red, image.GetPixel(4, 4));
    }

    /// <summary>방향 정보 1~8 모두에서 세운 결과가 같아야 한다.</summary>
    [Fact]
    public async Task 방향이_적힌_사진을_바로_세운다()
    {
        // 바로 세운 모습: 48×32, 네 모서리의 색이 모두 다르다
        static SKColor Upright(int x, int y) => (x < 24, y < 16) switch
        {
            (true, true) => SKColors.Red,
            (false, true) => SKColors.Lime,
            (true, false) => SKColors.Blue,
            _ => SKColors.White,
        };
        for (var orientation = 1; orientation <= 8; orientation++)
        {
            // 저장된 (x, y)에 들어 있는, 바로 세운 모습의 색. TIFF 6.0 규격의 "0번째 행과 열이 놓일 자리" 설명을 그대로 옮겼다.
            SKColor Stored(int x, int y) => orientation switch
            {
                1 => Upright(x, y),
                2 => Upright(47 - x, y),
                3 => Upright(47 - x, 31 - y),
                4 => Upright(x, 31 - y),
                5 => Upright(y, x),
                6 => Upright(47 - y, x),
                7 => Upright(47 - y, 31 - x),
                _ => Upright(y, 31 - x),
            };
            var (w, h) = orientation < 5 ? (48, 32) : (32, 48);
            using var stored = Solid(SKColors.White, w, h);
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) stored.SetPixel(x, y, Stored(x, y));
            var jpg = Save($"{orientation}.jpg", stored, SKEncodedImageFormat.Jpeg, 100);
            var bytes = await File.ReadAllBytesAsync(jpg, Token);
            await File.WriteAllBytesAsync(jpg, [.. bytes[..2], .. ExifOrientation((byte)orientation), .. bytes[2..]], Token);
            var tif = WriteTiff($"{orientation}.tif", w, h, Stored, orientation);

            foreach (var file in new[] { jpg, tif })
            {
                using var result = SKBitmap.Decode(await RunOne(Options(), file));
                Assert.True((48, 32) == (result.Width, result.Height), $"{Path.GetFileName(file)}: {result.Width}x{result.Height}");
                foreach (var (x, y) in new[] { (8, 8), (40, 8), (8, 24), (40, 24) })
                {
                    var actual = result.GetPixel(x, y);
                    Assert.True(Math.Abs(actual.Red - Upright(x, y).Red) + Math.Abs(actual.Green - Upright(x, y).Green)
                        + Math.Abs(actual.Blue - Upright(x, y).Blue) < 24, $"{Path.GetFileName(file)} ({x},{y}): {actual}");
                }
            }
        }
    }

    [Fact]
    public async Task 사진_정보는_결과에_남지_않는다()
    {
        var bytes = await File.ReadAllBytesAsync(Save("a.jpg", Solid(SKColors.Red), SKEncodedImageFormat.Jpeg), Token);
        var photo = Path.Combine(Root, "photo.jpg");
        await File.WriteAllBytesAsync(photo, [.. bytes[..2], .. ExifOrientation(1), .. bytes[2..]], Token);
        foreach (var format in Enum.GetValues<ImageFormat>())
        {
            var output = await File.ReadAllBytesAsync(await RunOne(Options(format), photo), Token);
            Assert.True(output.AsSpan().IndexOf("Exif"u8) < 0 && output.AsSpan().IndexOf("eXIf"u8) < 0 && output.AsSpan().IndexOf("EXIF"u8) < 0);
        }
    }

    [Fact]
    public async Task 투명한_부분은_고른_배경색이_된다()
    {
        var half = SaveColor("half.png", new(255, 0, 0, 128));
        var clear = SaveColor("clear.png", SKColors.Transparent);
        foreach (var background in new[] { SKColors.White, SKColors.Black, new SKColor(0, 100, 200) })
        {
            var options = Options(ImageFormat.Jpeg, background: background);
            using var a = SKBitmap.Decode(await RunOne(options, clear));
            AssertColor(background, a.GetPixel(4, 4));
            using var b = SKBitmap.Decode(await RunOne(options, half));
            AssertColor(new((byte)((255 * 128 + background.Red * 127) / 255), (byte)(background.Green * 127 / 255), (byte)(background.Blue * 127 / 255)),
                b.GetPixel(4, 4));
        }
        foreach (var format in new[] { ImageFormat.Png, ImageFormat.Webp })
        {
            using var kept = SKBitmap.Decode(await RunOne(Options(format), half));
            AssertColor(new(255, 0, 0, 128), kept.GetPixel(4, 4), 4);
        }
    }

    [Fact]
    public async Task 다른_색_공간으로_저장된_사진도_같은_색으로_보인다()
    {
        // 최근 휴대폰 사진이 쓰는 Display P3
        using var p3 = SKColorSpace.CreateRgb(SKColorSpaceTransferFn.Srgb, SKColorSpaceXyz.DisplayP3);
        using var image = new SKBitmap(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Opaque, p3));
        using (var pixels = image.PeekPixels())
        {
            pixels.GetPixelSpan<uint>().Fill(0xFF_32_64_C8); // R 200, G 100, B 50
        }
        // 눈에 보이는 색은 그대로 두고 sRGB 숫자로 바꾸면 이 값이다(별도 계산)
        var expected = P3ToSrgb(200, 100, 50);
        var jpg = Save("p3.jpg", image, SKEncodedImageFormat.Jpeg, 100);
        var tif = WriteTiff("p3.tif", 16, 16, (_, _) => new(200, 100, 50), icc: IccProfile(await File.ReadAllBytesAsync(jpg, Token)));
        string[] files = [jpg, Save("p3.png", image), tif];
        foreach (var file in files)
        {
            foreach (var format in Enum.GetValues<ImageFormat>())
            {
                using var data = SKData.Create(await RunOne(Options(format), file));
                using var codec = SKCodec.Create(data);
                using var raw = new SKBitmap(codec.Info);
                codec.GetPixels(codec.Info, raw.GetPixels());
                Assert.True(codec.Info.ColorSpace is null || codec.Info.ColorSpace.IsSrgb);
                AssertColor(expected, raw.GetPixel(8, 8), 4);
            }
        }
    }

    [Fact]
    public async Task 인쇄용_CMYK_사진과_팩스용_TIFF를_읽는다()
    {
        using var cmyk = SKBitmap.Decode(await RunOne(Options(), Fixture("cmyk.jpg")));
        var color = cmyk.GetPixel(8, 8);
        Log($"CMYK 청록 → {color}");
        Assert.True(color.Red < 60 && color.Green > 120 && color.Blue > 180, color.ToString());

        using var fax = SKBitmap.Decode(await RunOne(Options(), Fixture("fax-g4.tif")));
        AssertColor(SKColors.Black, fax.GetPixel(4, 16));
        AssertColor(SKColors.White, fax.GetPixel(28, 16));
    }

    [Fact]
    public async Task 여러_쪽이_든_TIFF는_모두_꺼낸다()
    {
        var path = Path.Combine(Root, "스캔.tif");
        SKColor[] colors = [SKColors.Red, SKColors.Lime, SKColors.Blue];
        using (var tiff = Tiff.Open(path, "w"))
        {
            foreach (var color in colors)
            {
                Fill(tiff, 8, 8, (_, _) => color, 1, null);
                tiff.WriteDirectory();
            }
        }
        var result = Assert.Single(await Run(Options(), path));
        Assert.Equal(["스캔_1.png", "스캔_2.png", "스캔_3.png"], result.Outputs.Select(Path.GetFileName));
        for (var i = 0; i < 3; i++)
        {
            using var image = SKBitmap.Decode(result.Outputs[i]);
            AssertColor(colors[i], image.GetPixel(4, 4));
        }
    }

    [Fact]
    public async Task 형식의_한계보다_크면_이유를_알려_준다()
    {
        var result = Assert.Single(await Run(Options(ImageFormat.Webp), SaveColor("long.png", SKColors.Red, 17_000, 2)));
        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Contains("16,383", result.Message);
    }

    private string WriteTiff(string name, int width, int height, Func<int, int, SKColor> color, int orientation = 1, byte[]? icc = null)
    {
        var path = Path.Combine(Root, name);
        using var tiff = Tiff.Open(path, "w");
        Fill(tiff, width, height, color, orientation, icc);
        return path;
    }

    private static void Fill(Tiff tiff, int width, int height, Func<int, int, SKColor> color, int orientation, byte[]? icc)
    {
        tiff.SetField(TiffTag.IMAGEWIDTH, width);
        tiff.SetField(TiffTag.IMAGELENGTH, height);
        tiff.SetField(TiffTag.BITSPERSAMPLE, 8);
        tiff.SetField(TiffTag.SAMPLESPERPIXEL, 3);
        tiff.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
        tiff.SetField(TiffTag.PHOTOMETRIC, Photometric.RGB);
        tiff.SetField(TiffTag.COMPRESSION, Compression.LZW);
        tiff.SetField(TiffTag.ROWSPERSTRIP, height);
        tiff.SetField(TiffTag.ORIENTATION, (Orientation)orientation);
        if (icc is not null) tiff.SetField(TiffTag.ICCPROFILE, icc.Length, icc);
        for (var y = 0; y < height; y++)
        {
            var row = Enumerable.Range(0, width).Select(x => color(x, y)).SelectMany(c => new[] { c.Red, c.Green, c.Blue }).ToArray();
            Assert.True(tiff.WriteScanline(row, y));
        }
    }

    private static byte[] ExifOrientation(byte value) =>
    [
        0xFF, 0xE1, 0x00, 0x22, .. "Exif\0\0"u8, .. "II"u8, 0x2A, 0, 8, 0, 0, 0,
        1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, value, 0, 0, 0, 0, 0, 0, 0,
    ];

    /// <summary>JPG의 APP2 구역에서 색 정보를 꺼낸다.</summary>
    private static byte[] IccProfile(byte[] jpg)
    {
        var name = jpg.AsSpan().IndexOf("ICC_PROFILE\0"u8);
        Assert.True(name > 0, "JPG에 색 정보가 없음");
        var length = jpg[name - 2] * 256 + jpg[name - 1];
        return jpg[(name + 14)..(name - 2 + length)];
    }

    private static byte[] Bmp(int width, int height, SKColor color)
    {
        var stride = (width * 3 + 3) / 4 * 4;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("BM"u8);
        writer.Write(54 + stride * height);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        for (var i = 0; i < 6; i++) writer.Write(0);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++) writer.Write([color.Blue, color.Green, color.Red]);
            writer.Write(new byte[stride - width * 3]);
        }
        return stream.ToArray();
    }

    private static SKColor P3ToSrgb(byte r, byte g, byte b)
    {
        static double Linear(byte v) => v / 255.0 is var c && c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static byte Encoded(double v)
        {
            v = Math.Clamp(v, 0, 1);
            return (byte)Math.Round(255 * (v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055));
        }
        var (lr, lg, lb) = (Linear(r), Linear(g), Linear(b));
        return new(
            Encoded(1.2249401 * lr - 0.2249404 * lg),
            Encoded(-0.0420569 * lr + 1.0420571 * lg),
            Encoded(-0.0196376 * lr - 0.0786361 * lg + 1.0982735 * lb));
    }
}
