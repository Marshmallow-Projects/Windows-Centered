# Builds assets\icon.ico from icon artwork (the artwork itself is not kept in the repository).
#
# The artwork is a square image of the icon on a plain white background. This script removes
# that background (including the anti-aliased edge, so there is no white fringe on dark taskbars),
# crops to the icon, and writes a Windows .ico with 16-256 px sizes: up to 64 px as 32-bit BMP
# frames and 256 px as PNG, the usual layout for Windows icons.
#
# Usage: powershell -ExecutionPolicy Bypass -File scripts\make-icon.ps1 path\to\artwork.webp
# Decoding WebP uses Windows' built-in WebP support (Windows 10 1809 or later). PNG also works.

param([string]$Source)

$ErrorActionPreference = 'Stop'
if (-not $Source -or -not (Test-Path $Source)) {
    throw 'Pass the path of the icon artwork, e.g. scripts\make-icon.ps1 C:\art\icon.webp'
}
$outFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\assets\icon.ico'))

Add-Type -ReferencedAssemblies PresentationCore, WindowsBase, System.Xaml, System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using D = System.Drawing;
using DI = System.Drawing.Imaging;
using D2 = System.Drawing.Drawing2D;
using WM = System.Windows.Media;
using WI = System.Windows.Media.Imaging;

public static class IconBuilder
{
    // Pixels whose red channel is at least this light count as the white background.
    private const int BackgroundRed = 235;
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

    public static string Build(string sourcePath, string outPath)
    {
        using (D.Bitmap art = ExtractArtwork(sourcePath))
        using (MemoryStream ico = new MemoryStream())
        using (BinaryWriter writer = new BinaryWriter(ico))
        {
            List<byte[]> frames = new List<byte[]>();
            foreach (int size in Sizes)
            {
                using (D.Bitmap scaled = Scale(art, size))
                {
                    frames.Add(size >= 256 ? Png(scaled) : Dib(scaled));
                }
            }

            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)Sizes.Length);
            int offset = 6 + 16 * Sizes.Length;
            for (int i = 0; i < Sizes.Length; i++)
            {
                byte dimension = Sizes[i] >= 256 ? (byte)0 : (byte)Sizes[i];
                writer.Write(dimension);
                writer.Write(dimension);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }

            foreach (byte[] frame in frames)
            {
                writer.Write(frame);
            }

            writer.Flush();
            File.WriteAllBytes(outPath, ico.ToArray());
            return art.Width + " px artwork, " + ico.Length + " bytes";
        }
    }

    // Decodes the source, removes the white background and crops to a square around the artwork.
    private static D.Bitmap ExtractArtwork(string path)
    {
        WI.BitmapSource source;
        using (FileStream stream = File.OpenRead(path))
        {
            source = WI.BitmapDecoder.Create(stream, WI.BitmapCreateOptions.PreservePixelFormat, WI.BitmapCacheOption.OnLoad).Frames[0];
        }

        source = new WI.FormatConvertedBitmap(source, WM.PixelFormats.Bgra32, null, 0);
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        byte[] px = new byte[stride * height];
        source.CopyPixels(px, stride, 0);

        // The outermost artwork pixel in each row and column. The icon is convex (a rounded square),
        // so everything between them is artwork and everything outside is background.
        int[] rowFirst = Filled(height, -1), rowLast = Filled(height, -1);
        int[] colFirst = Filled(width, -1), colLast = Filled(width, -1);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (px[y * stride + x * 4 + 2] < BackgroundRed)
                {
                    if (rowFirst[y] < 0) rowFirst[y] = x;
                    rowLast[y] = x;
                    if (colFirst[x] < 0) colFirst[x] = y;
                    colLast[x] = y;
                }
            }
        }

        int left = Array.FindIndex(colFirst, v => v >= 0), right = Array.FindLastIndex(colFirst, v => v >= 0);
        int top = Array.FindIndex(rowFirst, v => v >= 0), bottom = Array.FindLastIndex(rowFirst, v => v >= 0);
        if (left < 0 || top < 0)
        {
            throw new InvalidOperationException("No artwork found: the image is entirely white.");
        }

        // The red channel of the artwork's edge color, used to tell how much of an edge pixel it covers.
        int edgeRed = px[(top + (bottom - top) * 35 / 100) * stride + (left + (right - left) * 3 / 100) * 4 + 2];

        int side = Math.Max(right - left, bottom - top) + 1;
        int originX = left - (side - (right - left + 1)) / 2, originY = top - (side - (bottom - top + 1)) / 2;
        D.Bitmap art = new D.Bitmap(side, side, DI.PixelFormat.Format32bppArgb);
        DI.BitmapData data = art.LockBits(new D.Rectangle(0, 0, side, side), DI.ImageLockMode.WriteOnly, DI.PixelFormat.Format32bppArgb);
        byte[] output = new byte[data.Stride * side];
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                int sx = originX + x, sy = originY + y;
                if (sx < 0 || sy < 0 || sx >= width || sy >= height)
                {
                    continue;
                }

                int i = sy * stride + sx * 4;
                int red = px[i + 2];
                double coverage = Math.Min(
                    Coverage(sx, rowFirst[sy], rowLast[sy], red, edgeRed),
                    Coverage(sy, colFirst[sx], colLast[sx], red, edgeRed));
                if (coverage <= 0)
                {
                    continue;
                }

                int o = y * data.Stride + x * 4;
                for (int c = 0; c < 3; c++)
                {
                    // Undo the blend with the white background on edge pixels.
                    double value = (px[i + c] - (1 - coverage) * 255) / coverage;
                    output[o + c] = (byte)Math.Max(0, Math.Min(255, Math.Round(value)));
                }

                output[o + 3] = (byte)Math.Round(coverage * 255);
            }
        }

        System.Runtime.InteropServices.Marshal.Copy(output, 0, data.Scan0, output.Length);
        art.UnlockBits(data);
        return art;
    }

    private static double Coverage(int position, int first, int last, int red, int edgeRed)
    {
        if (first < 0 || position < first || position > last)
        {
            return 0;
        }

        if (position == first || position == last)
        {
            return Math.Max(0, Math.Min(1, (255.0 - red) / (255.0 - edgeRed)));
        }

        return 1;
    }

    private static D.Bitmap Scale(D.Bitmap art, int size)
    {
        D.Bitmap result = new D.Bitmap(size, size, DI.PixelFormat.Format32bppArgb);
        using (D.Graphics g = D.Graphics.FromImage(result))
        using (DI.ImageAttributes attributes = new DI.ImageAttributes())
        {
            g.CompositingMode = D2.CompositingMode.SourceCopy;
            g.InterpolationMode = D2.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = D2.PixelOffsetMode.HighQuality;
            attributes.SetWrapMode(D2.WrapMode.TileFlipXY);
            g.DrawImage(art, new D.Rectangle(0, 0, size, size), 0, 0, art.Width, art.Height, D.GraphicsUnit.Pixel, attributes);
        }

        return result;
    }

    private static byte[] Png(D.Bitmap bitmap)
    {
        using (MemoryStream stream = new MemoryStream())
        {
            bitmap.Save(stream, DI.ImageFormat.Png);
            return stream.ToArray();
        }
    }

    // 32-bit BMP icon frame: BITMAPINFOHEADER (double height), bottom-up BGRA rows, then a 1-bit AND mask.
    private static byte[] Dib(D.Bitmap bitmap)
    {
        int s = bitmap.Width;
        DI.BitmapData data = bitmap.LockBits(new D.Rectangle(0, 0, s, s), DI.ImageLockMode.ReadOnly, DI.PixelFormat.Format32bppArgb);
        byte[] px = new byte[data.Stride * s];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
        bitmap.UnlockBits(data);

        using (MemoryStream stream = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(stream))
        {
            w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            for (int row = s - 1; row >= 0; row--)
            {
                w.Write(px, row * data.Stride, s * 4);
            }

            int maskStride = (s + 31) / 32 * 4;
            byte[] mask = new byte[maskStride * s];
            for (int row = 0; row < s; row++)
            {
                int srcRow = s - 1 - row;
                for (int col = 0; col < s; col++)
                {
                    if (px[srcRow * data.Stride + col * 4 + 3] == 0)
                    {
                        mask[row * maskStride + col / 8] |= (byte)(0x80 >> (col % 8));
                    }
                }
            }

            w.Write(mask);
            w.Flush();
            return stream.ToArray();
        }
    }

    private static int[] Filled(int length, int value)
    {
        int[] array = new int[length];
        for (int i = 0; i < length; i++) array[i] = value;
        return array;
    }
}
'@

$summary = [IconBuilder]::Build([IO.Path]::GetFullPath($Source), $outFile)
Write-Host "Wrote $outFile ($summary)"
