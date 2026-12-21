using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class DdsPreview
{
    internal static bool TryDecodeDdsPixels(byte[] dds, out byte[]? pixels, out int width, out int height)
    {
        pixels = null; width = height = 0;
        try
        {
            if (dds == null || dds.Length < 128) return false;
            if (dds[0] != 'D' || dds[1] != 'D' || dds[2] != 'S' || dds[3] != ' ') return false;
            height = BitConverter.ToInt32(dds, 12);
            width = BitConverter.ToInt32(dds, 16);
            int mipMapCount = BitConverter.ToInt32(dds, 28);
            int pfFlags = BitConverter.ToInt32(dds, 80);
            uint fourCC = BitConverter.ToUInt32(dds, 84);
            int rgbBitCount = BitConverter.ToInt32(dds, 88);
            int rMask = BitConverter.ToInt32(dds, 92);
            int gMask = BitConverter.ToInt32(dds, 96);
            int bMask = BitConverter.ToInt32(dds, 100);
            int aMask = BitConverter.ToInt32(dds, 104);
            int headerSize = 128;
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096) return false;

            // DX10 extended header
            uint dxgiFormat = 0;
            if ((pfFlags & 0x4) != 0 && fourCC == 0x30315844) // 'DX10'
            {
                if (dds.Length < 148) return false;
                dxgiFormat = BitConverter.ToUInt32(dds, 128);
                headerSize = 148;
            }

            bool isUncompressed = (pfFlags & 0x40) != 0;
            pixels = new byte[width * height * 4];

            if (isUncompressed && rgbBitCount == 32)
            {
                int stride = width * 4;
                int needed = headerSize + stride * height;
                if (dds.Length < needed) return false;
                Buffer.BlockCopy(dds, headerSize, pixels, 0, stride * height);
                // convert to BGRA if needed
                if (rMask == 0x000000FF && gMask == 0x0000FF00 && bMask == 0x00FF0000)
                    for (int i = 0; i < pixels.Length; i += 4) { byte r = pixels[i]; pixels[i] = pixels[i+2]; pixels[i+2] = r; }
                return true;
            }

            // compressed formats
            bool isDxt1 = ((pfFlags & 0x4) != 0 && (fourCC == 0x31545844)) || dxgiFormat == 71 || dxgiFormat == 72; // DXT1 / BC1
            bool isDxt3 = ((pfFlags & 0x4) != 0 && (fourCC == 0x33545844)) || dxgiFormat == 74; // DXT3 / BC2
            bool isDxt5 = ((pfFlags & 0x4) != 0 && (fourCC == 0x35545844)) || dxgiFormat == 77 || dxgiFormat == 78; // DXT5 / BC3

            if (isDxt1 || isDxt3 || isDxt5)
            {
                int blockSize = isDxt1 ? 8 : 16;
                int blocksWide = Math.Max(1, (width + 3) / 4);
                int blocksHigh = Math.Max(1, (height + 3) / 4);
                int needed = headerSize + blocksWide * blocksHigh * blockSize;
                if (dds.Length < needed) return false;
                int p = headerSize;
                for (int by = 0; by < blocksHigh; by++)
                for (int bx = 0; bx < blocksWide; bx++)
                {
                    int blockOff = p; p += blockSize;
                    byte[] colors = new byte[16]; // 4 colors * 4 bytes BGRA
                    int cOff = blockOff;
                    if (isDxt3 || isDxt5) cOff += 8; // skip alpha block for color decode position
                    ushort c0 = BitConverter.ToUInt16(dds, cOff);
                    ushort c1 = BitConverter.ToUInt16(dds, cOff + 2);
                    Decode565(c0, colors, 0);
                    Decode565(c1, colors, 4);
                    if (isDxt1 && c0 <= c1)
                    {
                        colors[8] = (byte)((colors[0]+colors[4])/2); colors[9] = (byte)((colors[1]+colors[5])/2); colors[10] = (byte)((colors[2]+colors[6])/2); colors[11] = 255;
                        colors[12] = 0; colors[13] = 0; colors[14] = 0; colors[15] = 0;
                    }
                    else
                    {
                        colors[8] = (byte)((2*colors[0]+colors[4])/3); colors[9] = (byte)((2*colors[1]+colors[5])/3); colors[10] = (byte)((2*colors[2]+colors[6])/3); colors[11] = 255;
                        colors[12] = (byte)((colors[0]+2*colors[4])/3); colors[13] = (byte)((colors[1]+2*colors[5])/3); colors[14] = (byte)((colors[2]+2*colors[6])/3); colors[15] = 255;
                    }
                    uint code = BitConverter.ToUInt32(dds, cOff + 4);

                    // alpha
                    byte[] alpha = new byte[16];
                    for (int i=0;i<16;i++) alpha[i]=255;
                    if (isDxt3)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            byte ab = dds[blockOff + i];
                            alpha[i*2] = (byte)((ab & 0x0F) * 17);
                            alpha[i*2+1] = (byte)(((ab >> 4) & 0x0F) * 17);
                        }
                    }
                    else if (isDxt5)
                    {
                        byte a0 = dds[blockOff]; byte a1 = dds[blockOff+1];
                        byte[] at = new byte[8];
                        at[0]=a0; at[1]=a1;
                        if (a0 > a1) { for(int i=2;i<8;i++) at[i]=(byte)(((8-i)*a0 + (i-1)*a1)/7); }
                        else { for(int i=2;i<6;i++) at[i]=(byte)(((6-i)*a0 + (i-1)*a1)/5); at[6]=0; at[7]=255; }
                        ulong aidx = 0;
                        for (int i=0;i<6;i++) aidx |= ((ulong)dds[blockOff+2+i]) << (8*i);
                        for (int i=0;i<16;i++) alpha[i] = at[(int)((aidx >> (3*i)) & 7)];
                    }

                    for (int py = 0; py < 4; py++)
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx*4+px; int y = by*4+py;
                        if (x >= width || y >= height) continue;
                        int ci = (int)((code >> (2*(4*py+px))) & 3);
                        int dst = (y*width + x)*4;
                        pixels[dst+0] = colors[ci*4+0];
                        pixels[dst+1] = colors[ci*4+1];
                        pixels[dst+2] = colors[ci*4+2];
                        pixels[dst+3] = isDxt1 ? colors[ci*4+3] : alpha[py*4+px];
                    }
                }
                return true;
            }

            return false;
        }
        catch { pixels = null; width = height = 0; return false; }
    }

    private static void Decode565(ushort c, byte[] dst, int o)
    {
        int r = (c >> 11) & 31;
        int g = (c >> 5) & 63;
        int b = c & 31;
        dst[o+2] = (byte)((r<<3)|(r>>2));
        dst[o+1] = (byte)((g<<2)|(g>>4));
        dst[o+0] = (byte)((b<<3)|(b>>2));
        dst[o+3] = 255;
    }

    internal static ImageSource? TryDecodeDdsThumb(byte[] dds)
    {
        try
        {
            if (!TryDecodeDdsPixels(dds, out var pixels, out int width, out int height) || pixels == null) return null;
            int stride = width * 4;
            var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            bmp.Freeze();
            double scale = 96.0 / Math.Max(width, height);
            var scaled = new TransformedBitmap(bmp, new ScaleTransform(scale, scale));
            scaled.Freeze();
            return scaled;
        }
        catch { return null; }
    }
}
