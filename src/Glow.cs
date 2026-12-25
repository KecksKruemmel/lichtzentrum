using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

static class Art
{
    public static Stream Open(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    public static BitmapSource Load(string name, bool alpha = false)
    {
        var frame = BitmapFrame.Create(Open(name + ".png"), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        var plain = new FormatConvertedBitmap(frame, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, 0);
        var pixels = new int[plain.PixelWidth * plain.PixelHeight];
        plain.CopyPixels(pixels, plain.PixelWidth * 4, 0);
        var image = BitmapSource.Create(plain.PixelWidth, plain.PixelHeight, 96, 96, plain.Format, null, pixels, plain.PixelWidth * 4);
        image.Freeze();
        return image;
    }
}

sealed class Sheet
{
    readonly int width;
    readonly int[] image, light;

    public Sheet(string name)
    {
        var source = Art.Load(name);
        width = source.PixelWidth;
        image = new int[width * source.PixelHeight];
        light = new int[image.Length];
        source.CopyPixels(image, width * 4, 0);
        Art.Load(name + "_licht").CopyPixels(light, width * 4, 0);
    }

    public void Stamp(WriteableBitmap plate, WriteableBitmap mark, Int32Rect from, int x, int y)
    {
        plate.WritePixels(from, image, width * 4, x, y);
        mark.WritePixels(from, light, width * 4, x, y);
    }
}

sealed class Table
{
    public readonly int Width, Height;
    public readonly WriteableBitmap Image;
    readonly int[] pixels;

    public Table(int width, int height)
    {
        Width = width;
        Height = height;
        pixels = new int[width * height];
        Image = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
    }

    public void Set(int x, int y, Rgb c)
    {
        pixels[y * Width + x] = Rgb.Byte(Math.Sqrt(c.R)) << 16 | Rgb.Byte(Math.Sqrt(c.G)) << 8 | Rgb.Byte(Math.Sqrt(c.B));
    }

    public void Show() { Image.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Width * 4, 0); }
}

sealed class Glow : ShaderEffect
{
    static readonly PixelShader code = Read();
    static readonly DependencyProperty BaseProperty = RegisterPixelShaderSamplerProperty("Base", typeof(Glow), 0);
    static readonly DependencyProperty MarkProperty = RegisterPixelShaderSamplerProperty("Mark", typeof(Glow), 1, SamplingMode.NearestNeighbor);
    static readonly DependencyProperty LampsProperty = RegisterPixelShaderSamplerProperty("Lamps", typeof(Glow), 2, SamplingMode.Bilinear);
    static readonly DependencyProperty LightProperty = RegisterPixelShaderSamplerProperty("Light", typeof(Glow), 3);
    public static readonly DependencyProperty PowerProperty = Constant("Power", typeof(Point4D), new Point4D(), 0);
    public static readonly DependencyProperty SecondProperty = Constant("Second", typeof(Point3D), new Point3D(), 1);
    public static readonly DependencyProperty ThirdProperty = Constant("Third", typeof(Point3D), new Point3D(), 2);

    public Glow(BitmapSource mark, Table lamps, BitmapSource light, Point4D power)
    {
        PixelShader = code;
        SetValue(MarkProperty, new ImageBrush(mark));
        SetValue(LampsProperty, new ImageBrush(lamps.Image));
        SetValue(LightProperty, new ImageBrush(light ?? BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr32, null, new int[1], 4)));
        SetValue(PowerProperty, power);
        foreach (var p in new[] { BaseProperty, MarkProperty, LampsProperty, LightProperty, PowerProperty, SecondProperty, ThirdProperty }) UpdateShaderValue(p);
    }

    static DependencyProperty Constant(string name, Type type, object start, int register)
    {
        return DependencyProperty.Register(name, type, typeof(Glow), new UIPropertyMetadata(start, PixelShaderConstantCallback(register)));
    }

    static PixelShader Read()
    {
        var shader = new PixelShader();
        shader.SetStreamSource(Art.Open("Licht.ps"));
        return shader;
    }
}
