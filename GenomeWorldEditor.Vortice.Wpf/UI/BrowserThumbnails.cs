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

internal sealed class BrowserThumbnails
{
    private readonly WpfResourceResolver _resolver;
    private readonly Action<string> _trace;

    internal BrowserThumbnails(WpfResourceResolver resolver, Action<string> trace)
    {
        _resolver = resolver;
        _trace = trace;
    }

    internal static bool IsBrowserImage(string ext) =>
        ext == ".ximg" || ext == "._ximg" || ext == ".dds" || ext == ".tga" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp"
        || ext == ".xshmat" || ext == "._xmat" || ext == ".xmat";

    internal static bool IsBrowserMesh(string ext) =>
        ext == ".xcmsh" || ext == ".xmsh" || ext == ".xnvmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac" || ext == ".spt";

    internal static ImageSource MakeBackThumb()
    {
        try
        {
            int w=64,h=64;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(50,50,55)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h), 6, 6);
                var geo = new StreamGeometry();
                using (var gc = geo.Open())
                {
                    gc.BeginFigure(new Point(42,18), false, false);
                    gc.LineTo(new Point(22,32), true, false);
                    gc.LineTo(new Point(42,46), true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(null, new Pen(Brushes.LightGray, 3), geo);
                dc.DrawLine(new Pen(Brushes.LightGray, 3), new Point(22,32), new Point(46,32));
            }
            var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return MakeTypeThumb(".."); }
    }

    internal ImageSource? TryMakeThumbnail(string name) => TryMakeThumbnail(name, null);

    internal ImageSource? TryMakeIcon(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        try
        {
            string leaf = System.IO.Path.GetFileName(name.Replace('\\', '/'));
            byte[]? data = _resolver.ReadBytesByName(leaf);
            string ext = System.IO.Path.GetExtension(leaf).ToLowerInvariant();
            if (data == null)
            {
                string stem = System.IO.Path.GetFileNameWithoutExtension(leaf);
                foreach (string tryExt in new[] { ".ximg", "._ximg", ".dds", ".tga" })
                {
                    data = _resolver.ReadBytesByName(stem + tryExt);
                    if (data == null) continue;
                    ext = tryExt;
                    break;
                }
            }
            if (data == null) return null;
            if (ext == ".ximg" || ext == "._ximg" || ext == ".dds")
            {
                byte[] dds = (ext == ".dds") ? data : XimgParser.Parse(data).Payload;
                return DdsPreview.TryDecodeDdsThumb(dds);
            }
            if (ext == ".tga" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp")
            {
                using var ms = new System.IO.MemoryStream(data);
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.DecodePixelWidth = 96; bmp.EndInit(); bmp.Freeze();
                return bmp;
            }
            return null;
        }
        catch { return null; }
    }

    internal ImageSource? TryMakeThumbnail(string name, string? fullPath)
    {
        try
        {
            string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
            byte[]? ReadNamed()
            {
                if (!string.IsNullOrEmpty(fullPath) && System.IO.File.Exists(fullPath))
                {
                    try { return System.IO.File.ReadAllBytes(fullPath); } catch { }
                }
                return _resolver.ReadBytesByName(name);
            }
            // texture/image preview (real)
            if (ext == ".ximg" || ext == "._ximg" || ext == ".dds")
            {
                byte[]? data = ReadNamed();
                if (data == null) return MakeTypeThumb("IMG");
                byte[] dds = (ext == ".dds") ? data : XimgParser.Parse(data).Payload;
                return DdsPreview.TryDecodeDdsThumb(dds) ?? MakeTypeThumb("IMG");
            }
            if (ext == ".tga" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp")
            {
                byte[]? data = ReadNamed();
                if (data == null) return MakeTypeThumb("IMG");
                using var ms = new System.IO.MemoryStream(data);
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.DecodePixelWidth = 96; bmp.EndInit(); bmp.Freeze();
                return bmp;
            }
            // materials - try to show diffuse texture thumbnail
            if (ext == ".xshmat" || ext == "._xmat" || ext == ".xmat")
            {
                var mat = _resolver.TryLoadMaterialTextures(name);
                if (mat?.DiffuseDds != null) return DdsPreview.TryDecodeDdsThumb(mat.DiffuseDds) ?? MakeTypeThumb("MAT");
                return MakeTypeThumb("MAT");
            }
            // Mesh previews are queued separately.
            if (ext == ".xcmsh" || ext == ".xnvmsh") return MakeTypeThumb("MSH");
            if (ext == ".spt") return MakeTypeThumb("SPT");
            if (ext == ".xact" || ext == ".xmac" || ext == "._xmac") return MakeTypeThumb("ACT");
            if (ext == ".xmot" || ext == "._xmot") return MakePlayThumb();
            if (ext == ".pak") return MakeTypeThumb("PAK");
            if (ext == ".node") return MakeNodeThumb();
            if (ext == ".lrentdat") return MakeLrentdatThumb();
            if (ext == ".lrent") return MakeLrentThumb();
            if (ext == ".secdat") return MakeSecdatThumb();
            if (ext == ".sec") return MakeSecThumb();
            return null;
        }
        catch { return MakeTypeThumb(ExtensionLabel(name)); }
    }

    internal static string ExtensionLabel(string name)
    {
        var e = System.IO.Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
        return e.Length == 0 ? "?" : (e.Length > 3 ? e.Substring(0,3) : e);
    }

    internal async System.Threading.Tasks.Task<ImageSource?> RenderMeshAsync(
        string name, string? fullPath, System.Threading.CancellationToken token, bool fastPreview = false,
        int previewWidth = 0, int previewHeight = 0)
    {
        try
        {
            byte[]? bytes = null;
            if (!string.IsNullOrEmpty(fullPath) && System.IO.File.Exists(fullPath))
            {
                try { bytes = await File.ReadAllBytesAsync(fullPath, token); } catch (IOException) { }
                token.ThrowIfCancellationRequested();
            }
            if (bytes == null) bytes = _resolver.ReadBytesByName(name);
            if (bytes == null) return null;
            string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
            XmshData? mesh = null;
            if (ext == ".spt")
            {
                LoadedMeshData? tree = null;
                try
                {
                    if (!string.IsNullOrEmpty(fullPath) && System.IO.File.Exists(fullPath))
                        tree = _resolver.LoadMeshFromPath(fullPath);
                    if (tree == null) tree = _resolver.LoadMeshByName(name);
                }
                catch { tree = null; }
                if (tree != null) mesh = MeshFromLoaded(tree);
            }
            if (mesh == null || mesh.SubMeshes.Count == 0)
                mesh = AssetImportService.TryParseMeshForPreview(bytes, ext, name);
            if (mesh == null || mesh.SubMeshes.Count == 0) return null;


            // The resolver and its indexes belong to the editor. Only pass the
            // parsed preview and texture bytes to the background rasterizer.
            bool collision = ext == ".xnvmsh";
            var textures = new List<byte[]?>(mesh.SubMeshes.Count);
            foreach (var sm in mesh.SubMeshes)
            {
                token.ThrowIfCancellationRequested();
                if (collision)
                {
                    textures.Add(null);
                    continue;
                }
                try
                {
                    string matName = (sm.MaterialName ?? "").Trim().TrimEnd('_');
                    byte[]? texDds = null;
                    if (!string.IsNullOrWhiteSpace(sm.DiffuseTexture))
                    {
                        texDds = _resolver.TryLoadTextureByNameDirect(sm.DiffuseTexture);
                        if (texDds == null || texDds.Length == 0)
                            texDds = _resolver.TryLoadTextureDdsForMaterial(sm.DiffuseTexture);
                    }
                    if (!fastPreview)
                    {
                        if (texDds == null || texDds.Length == 0)
                            texDds = _resolver.TryLoadTextureDdsForMaterial(sm.MaterialName);
                        if ((texDds == null || texDds.Length == 0) && matName != (sm.MaterialName ?? ""))
                            texDds = _resolver.TryLoadTextureDdsForMaterial(matName);
                        if (texDds == null || texDds.Length == 0)
                        {
                            string baseName = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(matName));
                            if (string.IsNullOrWhiteSpace(baseName)) baseName = System.IO.Path.GetFileNameWithoutExtension(matName);
                            texDds = _resolver.TryLoadTextureByBaseName(baseName);
                        }
                        if (texDds == null || texDds.Length == 0)
                        {
                            var fuzzy = _resolver.ResolveByNameContains(matName);
                            if (fuzzy != null)
                            {
                                var mat2 = _resolver.TryLoadMaterialTextures(System.IO.Path.GetFileName(fuzzy));
                                texDds = mat2?.DiffuseDds;
                                if (texDds == null) texDds = _resolver.TryLoadTextureDdsForMaterial(System.IO.Path.GetFileName(fuzzy));
                            }
                        }
                        if ((texDds == null || texDds.Length == 0) && !string.IsNullOrWhiteSpace(name))
                        {
                            string meshBase = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(name));
                            texDds = _resolver.TryLoadTextureByBaseName(meshBase);
                        }
                    }
                    textures.Add(texDds);
                }
                catch { textures.Add(null); }
            }
            // Cave meshes should be shown as solid rock in the placement preview,
            // even if their source material carries an alpha channel for in-game use.
            bool forceOpaque = IsCavePreview(name, fullPath);
            // Turn the preview camera 180 degrees around its vertical axis so the
            // opposite side of the mesh faces the user.
            float previewYaw = 0.6f + (float)Math.PI;
            // The browser keeps cheap square thumbnails. The selected asset can
            // request a separate full-pane raster using the original geometry and DDS.
            int previewSize = fastPreview ? 96 : 128;
            int width = previewWidth > 0 ? Math.Clamp(previewWidth, 96, 2048) : previewSize;
            int height = previewHeight > 0 ? Math.Clamp(previewHeight, 96, 2048) : previewSize;
            var preview = await System.Threading.Tasks.Task.Run(
                () => Rasterize(mesh, textures, collision, token, previewYaw, 0.4f, width, height, forceOpaque: forceOpaque), token);
            if (preview != null && !token.IsCancellationRequested)
                _trace($"Thumb: {name} parts={textures.Count}");
            return preview;
        }
        catch { return null; }
    }

    private static bool IsCavePreview(string name, string? fullPath)
    {
        string value = ((name ?? "") + "/" + (fullPath ?? "")).Replace('\\', '/').ToLowerInvariant();
        return value.Contains("/cave/") || value.Contains("/caves/")
            || value.Contains("/cavern/") || value.Contains("/caverns/")
            || value.Contains("/grotte/") || value.Contains("/grotten/")
            || value.Contains("cave_") || value.Contains("_cave")
            || value.Contains("cavern") || value.Contains("grotte");
    }

    private static ImageSource? Rasterize(XmshData mesh, List<byte[]?> textures, bool collision, System.Threading.CancellationToken token, float yaw, float pitch, int W, int H, bool flipY = false, bool forceOpaque = false)
    {
        try
        {
            // bounds
            var min = new System.Numerics.Vector3(float.MaxValue); var max = new System.Numerics.Vector3(float.MinValue);
            int totalTris = 0;
            foreach (var sm in mesh.SubMeshes)
            {
                for (int i=0; i+2 < sm.Positions.Count; i+=3)
                {
                    var v = new System.Numerics.Vector3(sm.Positions[i], sm.Positions[i+1], sm.Positions[i+2]);
                    min = System.Numerics.Vector3.Min(min, v); max = System.Numerics.Vector3.Max(max, v);
                }
                totalTris += sm.Indices.Count / 3;
            }
            if (totalTris == 0) return null;
            var center = (min+max)*0.5f; float radius = Math.Max(0.001f, (max-min).Length()*0.5f);


            // camera like reset focus: look at center, fit whole mesh (orthographic fit)
            float cp = (float)Math.Cos(pitch), sp = (float)Math.Sin(pitch);
            float cy = (float)Math.Cos(yaw), sy = (float)Math.Sin(yaw);
            var forward = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(-cp*cy, -cp*sy, -sp));
            // same as camera: eye = center + dir*dist, forward = center-eye
            var dir = new System.Numerics.Vector3(cp*cy, cp*sy, sp);
            var eyeDir = System.Numerics.Vector3.Normalize(dir);
            var upAxis = Math.Abs(sp) > 0.9f ? new System.Numerics.Vector3(0,1,0) : new System.Numerics.Vector3(0,0,1);
            var right = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(-eyeDir, upAxis));
            var up = System.Numerics.Vector3.Cross(right, -eyeDir);

            var buf = new byte[W*H*4];
            var zbuf = new float[W*H];
            for(int i=0;i<zbuf.Length;i++) zbuf[i]=float.MaxValue;
            // Use one neutral background for all mesh previews. Alpha is still
            // composited per texel, but no checkerboard pattern is drawn.
            for(int y=0;y<H;y++)
            for(int x=0;x<W;x++)
            {
                int o=(y*W+x)*4;
                buf[o]=45; buf[o+1]=45; buf[o+2]=50; buf[o+3]=255;
            }

            // compute fit scale from projected bounds
            float minX=float.MaxValue,maxX=float.MinValue,minY=float.MaxValue,maxY=float.MinValue;
            foreach (var sm in mesh.SubMeshes)
            {
                var pos=sm.Positions;
                for(int i=0;i+2<pos.Count;i+=3)
                {
                    var p = new System.Numerics.Vector3(pos[i],pos[i+1],pos[i+2]) - center;
                    float x = System.Numerics.Vector3.Dot(p,right);
                    float y = System.Numerics.Vector3.Dot(p,up);
                    if (x<minX) minX=x; if (x>maxX) maxX=x;
                    if (y<minY) minY=y; if (y>maxY) maxY=y;
                }
            }
            float extX = Math.Max(0.001f, maxX-minX);
            float extY = Math.Max(0.001f, maxY-minY);
            float scale = Math.Min((W*0.82f)/extX, (H*0.82f)/extY);
            float midX = (minX+maxX)*0.5f;
            float midY = (minY+maxY)*0.5f;

            System.Numerics.Vector2 Project(System.Numerics.Vector3 p, out float z)
            {
                var d = p - center;
                float x = System.Numerics.Vector3.Dot(d,right) - midX;
                float y = System.Numerics.Vector3.Dot(d,up) - midY;
                z = System.Numerics.Vector3.Dot(d, -eyeDir) + radius * 4f; // depth bias so whole mesh is in front
                return new System.Numerics.Vector2(W*0.5f + x*scale, H*0.5f - y*scale);
            }

            int part = -1;
            foreach (var sm in mesh.SubMeshes)
            {
                token.ThrowIfCancellationRequested();
                part++;
                byte[]? texPixels = null; int tw=0, th=0;
                try
                {
                    var texDds = textures[part];
                    if (texDds != null && texDds.Length > 0)
                        DdsPreview.TryDecodeDdsPixels(texDds, out texPixels, out tw, out th);
                } catch { texPixels = null; }

                var pos = sm.Positions;
                var uvs = sm.Uvws;
                var idx = sm.Indices;
                bool cutout = !forceOpaque && ThumbCutout(sm.MaterialName, sm.DiffuseTexture);
                for (int i=0; i+2 < idx.Count; i+=3)
                {
                    if ((i & 4095) == 0) token.ThrowIfCancellationRequested();
                    int ia=(int)idx[i], ib=(int)idx[i+1], ic=(int)idx[i+2];
                    if ((ia*3+2)>=pos.Count || (ib*3+2)>=pos.Count || (ic*3+2)>=pos.Count) continue;
                    var a = new System.Numerics.Vector3(pos[ia*3],pos[ia*3+1],pos[ia*3+2]);
                    var b = new System.Numerics.Vector3(pos[ib*3],pos[ib*3+1],pos[ib*3+2]);
                    var c = new System.Numerics.Vector3(pos[ic*3],pos[ic*3+1],pos[ic*3+2]);
                    var n = System.Numerics.Vector3.Cross(b-a, c-a);
                    float nl = n.Length(); if (nl < 1e-6f) continue; n/=nl;
                    float shade = Math.Abs(System.Numerics.Vector3.Dot(n, System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0.4f,0.3f,1f))));
                    shade = 0.35f + 0.65f*shade;
                    var p0 = Project(a, out float z0);
                    var p1 = Project(b, out float z1);
                    var p2 = Project(c, out float z2);
                    if (z0<=0.0001f||z1<=0.0001f||z2<=0.0001f) continue;
                    int minx = Math.Max(0, (int)MathF.Floor(Math.Min(p0.X, Math.Min(p1.X, p2.X))));
                    int maxx = Math.Min(W-1, (int)MathF.Ceiling(Math.Max(p0.X, Math.Max(p1.X, p2.X))));
                    int miny = Math.Max(0, (int)MathF.Floor(Math.Min(p0.Y, Math.Min(p1.Y, p2.Y))));
                    int maxy = Math.Min(H-1, (int)MathF.Ceiling(Math.Max(p0.Y, Math.Max(p1.Y, p2.Y))));
                    float denom = (p1.Y-p2.Y)*(p0.X-p2.X) + (p2.X-p1.X)*(p0.Y-p2.Y);
                    if (Math.Abs(denom) < 1e-5f) continue;
                    float ua=0,va=0,ub=0,vb=0,uc=0,vc=0;
                    if (uvs != null && (ia*3+1) < uvs.Count && (ib*3+1) < uvs.Count && (ic*3+1) < uvs.Count)
                    { ua=uvs[ia*3]; va=uvs[ia*3+1]; ub=uvs[ib*3]; vb=uvs[ib*3+1]; uc=uvs[ic*3]; vc=uvs[ic*3+1]; }
                    for (int py=miny;py<=maxy;py++)
                    for (int px=minx;px<=maxx;px++)
                    {
                        float pxx=px+0.5f, pyy=py+0.5f;
                        float w0=((p1.Y-p2.Y)*(pxx-p2.X) + (p2.X-p1.X)*(pyy-p2.Y))/denom;
                        float w1=((p2.Y-p0.Y)*(pxx-p2.X) + (p0.X-p2.X)*(pyy-p2.Y))/denom;
                        float w2=1f-w0-w1;
                        if (w0<0||w1<0||w2<0) continue;
                        float z = 1f/(w0/Math.Max(0.01f,z0)+w1/Math.Max(0.01f,z1)+w2/Math.Max(0.01f,z2));
                        int idxx=py*W+px;
                        if (z >= zbuf[idxx]) continue;
                        byte rr=(byte)(140*shade), gg=(byte)(155*shade), bb=(byte)(170*shade);
                        if (collision)
                        {
                            float light = 0.30f + 0.70f * shade;
                            rr = (byte)(AssetImportService.CollisionRed * light);
                            gg = (byte)(AssetImportService.CollisionGreen * light);
                            bb = (byte)(AssetImportService.CollisionBlue * light);
                        }
                        byte alpha = 255;
                        if (!collision && texPixels != null && tw > 0 && th > 0)
                        {
                            float uu = ua*w0 + ub*w1 + uc*w2;
                            float vv = va*w0 + vb*w1 + vc*w2;
                            int tx = ((int)(uu*tw) % tw + tw) % tw;
                            int ty = ((int)(vv*th) % th + th) % th;
                            int to = (ty*tw + tx)*4;
                            if (to+3 < texPixels.Length)
                            {
                                alpha = forceOpaque ? (byte)255 : texPixels[to+3];
                                if (!forceOpaque && (alpha == 0 || (cutout && alpha < 11))) continue;
                                bb = (byte)(texPixels[to+0]*shade);
                                gg = (byte)(texPixels[to+1]*shade);
                                rr = (byte)(texPixels[to+2]*shade);
                            }
                        }
                        int o=idxx*4;
                        if (!forceOpaque && alpha < 255)
                        {
                            float blendAlpha = alpha / 255f;
                            bb = (byte)(bb * blendAlpha + buf[o] * (1f - blendAlpha));
                            gg = (byte)(gg * blendAlpha + buf[o+1] * (1f - blendAlpha));
                            rr = (byte)(rr * blendAlpha + buf[o+2] * (1f - blendAlpha));
                        }
                        zbuf[idxx]=z;
                        buf[o]=bb; buf[o+1]=gg; buf[o+2]=rr; buf[o+3]=255;
                    }
                }
            }
            if (flipY)
            {
                var flipped = new byte[buf.Length];
                int stride = W * 4;
                for (int y = 0; y < H; y++)
                    Buffer.BlockCopy(buf, y * stride, flipped, (H - 1 - y) * stride, stride);
                buf = flipped;
            }
            var bmp = BitmapSource.Create(W,H,96,96, PixelFormats.Bgra32, null, buf, W*4);
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    static bool ThumbCutout(string? material, string? diffuse)
    {
        string n = ((material ?? "") + " " + (diffuse ?? "")).ToLowerInvariant();
        return n.Contains("leaf") || n.Contains("frond") || n.Contains("needle") || n.Contains("foliage");
    }

    static XmshData MeshFromLoaded(LoadedMeshData loaded)
    {
        var mesh = new XmshData();
        if (loaded.SubMeshes == null) return mesh;
        for (int si = 0; si < loaded.SubMeshes.Length; si++)
        {
            var src = loaded.SubMeshes[si];
            if (src == null || src.Vertices == null || src.Indices == null) continue;
            var sm = new XmshData.SubMesh();
            sm.MaterialName = src.MaterialName ?? "";
            sm.DiffuseTexture = src.DiffuseTextureName ?? "";
            for (int i = 0; i < src.Vertices.Length; i++)
            {
                var v = src.Vertices[i];
                sm.Positions.Add(v.Position.X);
                sm.Positions.Add(v.Position.Y);
                sm.Positions.Add(v.Position.Z);
                sm.Normals.Add(v.Normal.X);
                sm.Normals.Add(v.Normal.Y);
                sm.Normals.Add(v.Normal.Z);
                sm.Uvws.Add(v.TextureCoordinate.X);
                sm.Uvws.Add(v.TextureCoordinate.Y);
                sm.Uvws.Add(0f);
            }
            for (int i = 0; i < src.Indices.Length; i++) sm.Indices.Add(src.Indices[i]);
            if (sm.Positions.Count > 0 && sm.Indices.Count > 0) mesh.SubMeshes.Add(sm);
        }
        return mesh;
    }

    private static ImageSource MakePlayThumb()
    {
        try
        {
            int w=64,h=64;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h), 6, 6);
                var tri = new StreamGeometry();
                using (var gc = tri.Open())
                {
                    gc.BeginFigure(new Point(22,18), true, true);
                    gc.LineTo(new Point(46,32), true, false);
                    gc.LineTo(new Point(22,46), true, false);
                }
                tri.Freeze();
                dc.DrawGeometry(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,200,120)), null, tri);
            }
            var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return MakeTypeThumb("ANI"); }
    }

    private static ImageSource MakeNodeThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                Brush b = new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,170,220));
                Pen p = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(70,100,140)),1);
                void Cube(double x,double y,double s){ dc.DrawRectangle(b,p,new Rect(x,y,s,s)); dc.DrawLine(p,new Point(x,y),new Point(x+s*0.4,y-s*0.4)); dc.DrawLine(p,new Point(x+s,y),new Point(x+s+s*0.4,y-s*0.4)); dc.DrawLine(p,new Point(x+s*0.4,y-s*0.4),new Point(x+s+s*0.4,y-s*0.4)); dc.DrawLine(p,new Point(x+s+s*0.4,y-s*0.4),new Point(x+s+s*0.4,y+s-s*0.4)); dc.DrawLine(p,new Point(x+s,y+s),new Point(x+s+s*0.4,y+s-s*0.4)); }
                Cube(14,30,14); Cube(32,22,12); Cube(28,38,10);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("NOD"); }
    }

    private static void DrawHuman(DrawingContext dc, double cx, double cy, double s, Brush brush, Pen pen)
    {
        dc.DrawEllipse(brush, pen, new Point(cx, cy- s*0.55), s*0.18, s*0.18); // head
        dc.DrawLine(pen, new Point(cx, cy-s*0.35), new Point(cx, cy+s*0.2)); // body
        dc.DrawLine(pen, new Point(cx-s*0.35, cy-s*0.1), new Point(cx+s*0.35, cy-s*0.1)); // arms
        dc.DrawLine(pen, new Point(cx, cy+s*0.2), new Point(cx-s*0.25, cy+s*0.7)); // leg
        dc.DrawLine(pen, new Point(cx, cy+s*0.2), new Point(cx+s*0.25, cy+s*0.7)); // leg
    }

    private static ImageSource MakeLrentdatThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                Pen pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120)),1.6);
                Brush head = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120));
                DrawHuman(dc, 22, 38, 18, head, pen);
                DrawHuman(dc, 38, 34, 16, head, pen);
                DrawHuman(dc, 48, 42, 14, head, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("LRT"); }
    }

    private static void DrawLeaf(DrawingContext dc, double x, double y, double w, double h)
    {
        var fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,140,90));
        var stroke = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(170,210,170)),1);
        dc.DrawRectangle(fill, stroke, new Rect(x,y,w,h));
        dc.DrawLine(stroke, new Point(x+w*0.65,y), new Point(x+w*0.65,y+h*0.35));
        dc.DrawLine(stroke, new Point(x+w*0.65,y+h*0.35), new Point(x+w,y+h*0.35));
    }

    private static ImageSource MakeLrentThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                DrawLeaf(dc, 5,5,14,18);
                Pen pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120)),1.5);
                Brush head = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120));
                DrawHuman(dc, 28, 40, 16, head, pen);
                DrawHuman(dc, 44, 36, 14, head, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("LR"); }
    }

    private static void DrawSecdatShape(DrawingContext dc, double ox, double oy, double scale, Brush fill, Pen pen)
    {
        var geo = new StreamGeometry();
        using (var gc=geo.Open())
        {
            gc.BeginFigure(new Point(ox + 10*scale, oy + 22*scale), true, true);
            gc.LineTo(new Point(ox + 30*scale, oy + 10*scale), true, false);
            gc.LineTo(new Point(ox + 54*scale, oy + 20*scale), true, false);
            gc.LineTo(new Point(ox + 50*scale, oy + 46*scale), true, false);
            gc.LineTo(new Point(ox + 26*scale, oy + 54*scale), true, false);
            gc.LineTo(new Point(ox + 8*scale,  oy + 42*scale), true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(fill, pen, geo);
    }

    private static ImageSource MakeSecdatThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                var pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,200,140)),1.8);
                var fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30,120,200,140));
                DrawSecdatShape(dc, 0, 0, 1.0, fill, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("SEC"); }
    }

    private static ImageSource MakeSecThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                DrawLeaf(dc, 5,5,14,18);
                var fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30,120,200,140));
                var pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,200,140)),1.2);
                DrawSecdatShape(dc, 14, 18, 0.35, fill, pen);
                DrawSecdatShape(dc, 28, 26, 0.35, fill, pen);
                DrawSecdatShape(dc, 18, 34, 0.35, fill, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("SEC"); }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource> _typeThumbCache = new();
    internal static ImageSource MakeTypeThumb(string label)
    {
        if (_typeThumbCache.TryGetValue(label, out var cached)) return cached;
        var img = MakeTypeThumbCore(label);
        _typeThumbCache[label] = img;
        return img;
    }
    private static ImageSource MakeTypeThumbCore(string label)
    {
        try
        {
            int w=64,h=64;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(55,55,60)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h), 6, 6);
                var ft = new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 14, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((w-ft.Width)/2, (h-ft.Height)/2));
            }
            var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return null; }
    }

    const float CardYaw = 1.57079637f;

    internal async System.Threading.Tasks.Task<ImageSource?> RenderCardMeshAsync(
        string name, System.Threading.CancellationToken token, string kind = "item")
    {
        try
        {
            string key = (kind ?? "").ToLowerInvariant();
            bool facial = key == "hair" || key == "beard" || key == "helmet";
            bool upright = key == "potion" || key == "drink" || key == "plant";
            bool ring = key == "ring";
            bool body = key == "body" || key == "armor";
            var loaded = await LoadCardMesh(name, token, zUpCompiledMesh: !facial && !upright);
            if (loaded == null) return null;
            float yaw = facial ? 0.6f + (float)Math.PI : (ring || body ? CardYaw : CardYaw + (float)Math.PI);
            float pitch = facial ? 0.4f : (key == "ranged" ? 1.57079637f : (ring ? 0.7853982f : 0f));
            bool flipY = false;
            var preview = await System.Threading.Tasks.Task.Run(
                () => Rasterize(loaded.Value.mesh, loaded.Value.textures, false, token, yaw, pitch, 128, 160, flipY), token);
            if (preview != null && !token.IsCancellationRequested)
                _trace($"Card: {name} parts={loaded.Value.textures.Count}");
            return preview;
        }
        catch { return null; }
    }

    internal async System.Threading.Tasks.Task<ImageSource?> RenderNpcAsync(
        string bodyVisual, string headVisual, string hairVisual, string beardVisual, string helmetVisual, System.Threading.CancellationToken token)
    {
        try
        {
            string bodyName = CardMeshName(bodyVisual);
            string headName = CardMeshName(headVisual);
            if (bodyName.Length == 0 || headName.Length == 0) return null;
            var body = await LoadCardMesh(bodyName, token);
            var head = await LoadCardMesh(headName, token);
            if (body == null || head == null) return null;
            var mesh = new XmshData();
            var textures = new List<byte[]?>();
            AppendMesh(mesh, textures, body.Value.mesh, body.Value.textures);
            AppendMesh(mesh, textures, head.Value.mesh, head.Value.textures);
            string hairName = CardMeshName(hairVisual);
            string helmetName = CardMeshName(helmetVisual);
            if (hairName.Length > 0 && helmetName.Length == 0)
            {
                var hair = await LoadCardMesh(hairName, token, zUpCompiledMesh: false);
                if (hair != null && TrySeatFacial(hair.Value.mesh, headName, "Slot_Hair"))
                    AppendMesh(mesh, textures, hair.Value.mesh, hair.Value.textures);
            }
            string beardName = CardMeshName(beardVisual);
            if (beardName.Length > 0)
            {
                var beard = await LoadCardMesh(beardName, token, zUpCompiledMesh: false);
                if (beard != null && TrySeatFacial(beard.Value.mesh, headName, "Slot_Beard"))
                    AppendMesh(mesh, textures, beard.Value.mesh, beard.Value.textures);
            }
            if (helmetName.Length > 0)
            {
                var helmet = await LoadCardMesh(helmetName, token, zUpCompiledMesh: false);
                if (helmet != null && TrySeatFacial(helmet.Value.mesh, headName, "Slot_Helmet"))
                    AppendMesh(mesh, textures, helmet.Value.mesh, helmet.Value.textures);
            }
            var preview = await System.Threading.Tasks.Task.Run(
                () => Rasterize(mesh, textures, false, token, CardYaw, 0f, 360, 640), token);
            if (preview != null && !token.IsCancellationRequested)
                _trace($"NpcCard: {bodyName}+{headName} parts={textures.Count}");
            return preview;
        }
        catch { return null; }
    }

    internal async System.Threading.Tasks.Task<ImageSource?> RenderFacialHeadAsync(
        string headVisual, string partVisual, string kind, System.Threading.CancellationToken token, int width = 128, int height = 160)
    {
        try
        {
            string headName = CardMeshName(headVisual);
            string partName = CardMeshName(partVisual);
            string key = (kind ?? "").ToLowerInvariant();
            string slot = key == "beard" ? "Slot_Beard" : key == "helmet" ? "Slot_Helmet" : "Slot_Hair";
            if (headName.Length == 0 || partName.Length == 0) return null;
            var head = await LoadCardMesh(headName, token);
            var part = await LoadCardMesh(partName, token, zUpCompiledMesh: false);
            if (head == null || part == null) return null;
            if (!TrySeatFacial(part.Value.mesh, headName, slot)) return null;
            var mesh = new XmshData();
            var textures = new List<byte[]?>();
            AppendMesh(mesh, textures, head.Value.mesh, head.Value.textures);
            AppendMesh(mesh, textures, part.Value.mesh, part.Value.textures);
            var preview = await System.Threading.Tasks.Task.Run(
                () => Rasterize(mesh, textures, false, token, CardYaw, 0f, width, height), token);
            if (preview != null && !token.IsCancellationRequested)
                _trace($"FacialHead: {headName}+{partName} slot={slot}");
            return preview;
        }
        catch { return null; }
    }

    internal static ImageSource MakeSlotPictogram(string kind)
    {
        try
        {
            int w = 96, h = 96;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 42, 46)),
                    new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90, 90, 95)), 1),
                    new Rect(0, 0, w, h), 6, 6);
                var ink = new SolidColorBrush(System.Windows.Media.Color.FromRgb(197, 106, 34));
                ink.Freeze();
                var pen = new Pen(ink, 3);
                string key = (kind ?? "").ToLowerInvariant();
                if (key == "shield")
                {
                    var geo = new StreamGeometry();
                    using (var gc = geo.Open())
                    {
                        gc.BeginFigure(new Point(48, 16), true, true);
                        gc.LineTo(new Point(74, 28), true, false);
                        gc.LineTo(new Point(70, 62), true, false);
                        gc.LineTo(new Point(48, 80), true, false);
                        gc.LineTo(new Point(26, 62), true, false);
                        gc.LineTo(new Point(22, 28), true, false);
                    }
                    geo.Freeze();
                    dc.DrawGeometry(null, pen, geo);
                }
                else if (key == "ranged")
                {
                    dc.DrawLine(pen, new Point(30, 18), new Point(30, 78));
                    dc.DrawLine(pen, new Point(30, 18), new Point(68, 48));
                    dc.DrawLine(pen, new Point(30, 78), new Point(68, 48));
                    dc.DrawLine(pen, new Point(30, 48), new Point(68, 48));
                }
                else if (key == "hair")
                {
                    dc.DrawEllipse(null, pen, new Point(48, 42), 22, 18);
                    dc.DrawLine(pen, new Point(28, 48), new Point(26, 70));
                    dc.DrawLine(pen, new Point(68, 48), new Point(70, 70));
                }
                else if (key == "helmet")
                {
                    dc.DrawEllipse(null, pen, new Point(48, 50), 24, 20);
                    dc.DrawLine(pen, new Point(28, 58), new Point(68, 58));
                }
                else if (key == "beard")
                {
                    dc.DrawLine(pen, new Point(30, 34), new Point(48, 78));
                    dc.DrawLine(pen, new Point(66, 34), new Point(48, 78));
                    dc.DrawLine(pen, new Point(34, 50), new Point(62, 50));
                }
                else if (key == "amulet")
                {
                    dc.DrawEllipse(null, pen, new Point(48, 58), 12, 12);
                    dc.DrawLine(pen, new Point(36, 28), new Point(48, 46));
                    dc.DrawLine(pen, new Point(60, 28), new Point(48, 46));
                }
                else if (key == "ring")
                {
                    dc.DrawEllipse(null, pen, new Point(48, 50), 18, 18);
                    dc.DrawEllipse(null, pen, new Point(48, 50), 10, 10);
                }
                else
                {
                    dc.DrawLine(pen, new Point(48, 14), new Point(48, 70));
                    dc.DrawLine(pen, new Point(34, 62), new Point(62, 62));
                    dc.DrawLine(pen, new Point(48, 70), new Point(48, 82));
                }
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return MakeTypeThumb("NPC"); }
    }

    static string CardMeshName(string? visual)
    {
        if (string.IsNullOrWhiteSpace(visual)) return "";
        string leaf = System.IO.Path.GetFileName(visual.Replace('\\', '/'));
        string ext = System.IO.Path.GetExtension(leaf);
        if (ext.Equals(".fxa", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".xmac", StringComparison.OrdinalIgnoreCase)
            || ext.Equals("._xmac", StringComparison.OrdinalIgnoreCase))
            return System.IO.Path.GetFileNameWithoutExtension(leaf) + ".xact";
        return leaf;
    }

    async System.Threading.Tasks.Task<(XmshData mesh, List<byte[]?> textures)?> LoadCardMesh(
        string name, System.Threading.CancellationToken token, bool zUpCompiledMesh = true)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        byte[]? bytes = _resolver.ReadBytesByName(name);
        if (bytes == null) return null;
        string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
        XmshData? mesh = AssetImportService.TryParseMeshForPreview(bytes, ext, name);
        if (mesh == null || mesh.SubMeshes.Count == 0) return null;
        if (zUpCompiledMesh && (ext == ".xcmsh" || ext == ".xmsh" || ext == "._xcmsh"))
            XmshParser.ApplyZUpTransform(mesh);
        var textures = new List<byte[]?>(mesh.SubMeshes.Count);
        foreach (var sm in mesh.SubMeshes)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                string matName = (sm.MaterialName ?? "").Trim().TrimEnd('_');
                byte[]? texDds = null;
                if (!string.IsNullOrWhiteSpace(sm.DiffuseTexture))
                {
                    texDds = _resolver.TryLoadTextureByNameDirect(sm.DiffuseTexture);
                    if (texDds == null || texDds.Length == 0)
                        texDds = _resolver.TryLoadTextureDdsForMaterial(sm.DiffuseTexture);
                }
                if (texDds == null || texDds.Length == 0)
                    texDds = _resolver.TryLoadTextureDdsForMaterial(sm.MaterialName);
                if ((texDds == null || texDds.Length == 0) && matName != (sm.MaterialName ?? ""))
                    texDds = _resolver.TryLoadTextureDdsForMaterial(matName);
                if (texDds == null || texDds.Length == 0)
                {
                    string baseName = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(matName));
                    if (string.IsNullOrWhiteSpace(baseName)) baseName = System.IO.Path.GetFileNameWithoutExtension(matName);
                    texDds = _resolver.TryLoadTextureByBaseName(baseName);
                }
                if (texDds == null || texDds.Length == 0)
                {
                    var fuzzy = _resolver.ResolveByNameContains(matName);
                    if (fuzzy != null)
                    {
                        var mat2 = _resolver.TryLoadMaterialTextures(System.IO.Path.GetFileName(fuzzy));
                        texDds = mat2?.DiffuseDds;
                        if (texDds == null) texDds = _resolver.TryLoadTextureDdsForMaterial(System.IO.Path.GetFileName(fuzzy));
                    }
                }
                if ((texDds == null || texDds.Length == 0) && !string.IsNullOrWhiteSpace(name))
                {
                    string meshBase = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(name));
                    texDds = _resolver.TryLoadTextureByBaseName(meshBase);
                }
                textures.Add(texDds);
            }
            catch { textures.Add(null); }
        }
        return (mesh, textures);
    }

    static void AppendMesh(XmshData dest, List<byte[]?> textures, XmshData src, List<byte[]?> srcTex)
    {
        for (int i = 0; i < src.SubMeshes.Count; i++)
        {
            dest.SubMeshes.Add(src.SubMeshes[i]);
            textures.Add(i < srcTex.Count ? srcTex[i] : null);
        }
    }

    bool TrySeatHair(XmshData hair, string headActorName)
    {
        return TrySeatFacial(hair, headActorName, "Slot_Hair");
    }

    bool TrySeatFacial(XmshData hair, string headActorName, string slotName)
    {
        try
        {
            byte[]? bytes = _resolver.ReadBytesByName(headActorName);
            if (bytes == null || bytes.Length == 0) return false;
            var actor = XactActor.Read(bytes, headActorName);
            var g = AnimationRuntime.ComputeGlobals(actor, null, 0);
            System.Numerics.Matrix4x4 slot = System.Numerics.Matrix4x4.Identity;
            bool ok = false;
            for (int i = 0; i < actor.Nodes.Count && i < g.Length; i++)
            {
                string n = actor.Nodes[i].Name ?? "";
                if (n.Contains(slotName, StringComparison.OrdinalIgnoreCase))
                {
                    slot = g[i];
                    ok = true;
                    break;
                }
            }
            if (!ok) return false;
            foreach (var sm in hair.SubMeshes)
            {
                for (int i = 0; i + 2 < sm.Positions.Count; i += 3)
                {
                    var p = System.Numerics.Vector3.Transform(
                        new System.Numerics.Vector3(sm.Positions[i], sm.Positions[i + 1], sm.Positions[i + 2]), slot);
                    sm.Positions[i] = p.X;
                    sm.Positions[i + 1] = p.Y;
                    sm.Positions[i + 2] = p.Z;
                }
            }
            return true;
        }
        catch { return false; }
    }

}
