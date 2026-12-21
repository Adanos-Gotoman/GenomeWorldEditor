// Exports a Gothic .spt through SpeedTree RT 1.6: LoadTree, Compute(seed 1), GetGeometry at LOD 1.
// Seed 1 keeps the seed stored in the file. Coordinates stay Y-up; the editor swaps Y/Z.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cstdio>
#include <cmath>
#include <cstring>
#include <string>
#include "SpeedTreeRT.h"

static std::string TexName(const char* p)
{
    if (!p || !p[0]) return "";
    std::string s(p);
    size_t sl = s.find_last_of("\\/");
    if (sl != std::string::npos) s = s.substr(sl + 1);
    size_t dot = s.find_last_of('.');
    if (dot != std::string::npos)
    {
        std::string ext = s.substr(dot);
        if (_stricmp(ext.c_str(), ".dds") != 0)
            s = s.substr(0, dot) + ".dds";
    }
    else
        s += ".dds";
    for (size_t i = 0; i < s.size(); ++i)
        if (s[i] == ' ') s[i] = '_';
    return s;
}

static void WriteVert(FILE* f, int& count, float x, float y, float z, float nx, float ny, float nz, float u, float v)
{
    fprintf(f, "v %.7g %.7g %.7g\n", x, y, z);
    fprintf(f, "vn %.7g %.7g %.7g\n", nx, ny, nz);
    fprintf(f, "vt %.7g %.7g\n", u, v);
    ++count;
}

static void EmitIndexed(FILE* f, int& count, const char* material, const CSpeedTreeRT::SGeometry::SIndexed& src)
{
    if (!src.m_pCoords || src.m_usVertexCount < 3 || !src.m_pStrips || src.m_usNumStrips == 0)
        return;
    fprintf(f, "usemtl %s\n", material);
    int base = count;
    for (unsigned short i = 0; i < src.m_usVertexCount; ++i)
    {
        const float* c = src.m_pCoords + i * 3;
        float nx = 0.f, ny = 1.f, nz = 0.f;
        if (src.m_pNormals)
        {
            nx = src.m_pNormals[i * 3];
            ny = src.m_pNormals[i * 3 + 1];
            nz = src.m_pNormals[i * 3 + 2];
        }
        float u = 0.f, v = 0.f;
        if (src.m_pTexCoords0)
        {
            u = src.m_pTexCoords0[i * 2];
            v = src.m_pTexCoords0[i * 2 + 1];
        }
        WriteVert(f, count, c[0], c[1], c[2], nx, ny, nz, u, v);
    }
    for (unsigned short s = 0; s < src.m_usNumStrips; ++s)
    {
        const unsigned short* strip = src.m_pStrips[s];
        unsigned short n = src.m_pStripLengths ? src.m_pStripLengths[s] : 0;
        if (!strip || n < 3) continue;
        for (unsigned short k = 0; k + 2 < n; ++k)
        {
            int a = strip[k];
            int b = strip[k + 1];
            int c = strip[k + 2];
            if (a == b || b == c || a == c) continue;
            if (a < 0 || b < 0 || c < 0 || a >= src.m_usVertexCount || b >= src.m_usVertexCount || c >= src.m_usVertexCount)
                continue;
            if (k & 1) { int t = b; b = c; c = t; }
            int ia = base + a + 1;
            int ib = base + b + 1;
            int ic = base + c + 1;
            fprintf(f, "f %d/%d/%d %d/%d/%d %d/%d/%d\n", ia, ia, ia, ib, ib, ib, ic, ic, ic);
        }
    }
}

static float Dot3(const float* a, const float* b)
{
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
}

static float Len3(const float* a)
{
    return sqrtf(Dot3(a, a));
}

static bool Norm3(float* a)
{
    float len = Len3(a);
    if (len < 1e-6f) return false;
    a[0] /= len; a[1] /= len; a[2] /= len;
    return true;
}

// A dimmed leaf stores a near-zero tangent (branch code crosses the normal with a
// collapsed down vector). That used to keep the camera-facing card, which reads
// as one tree billboard. Rebuild the card in the leaf's own plane instead.
static bool FrameFromNormal(float nx, float ny, float nz, float* axisU, float* axisV)
{
    float n[3] = { nx, ny, nz };
    if (!Norm3(n)) return false;
    float refx = 0.f, refy = 1.f, refz = 0.f;
    if (fabsf(n[1]) > 0.85f) { refx = 1.f; refy = 0.f; refz = 0.f; }
    axisU[0] = n[1] * refz - n[2] * refy;
    axisU[1] = n[2] * refx - n[0] * refz;
    axisU[2] = n[0] * refy - n[1] * refx;
    if (!Norm3(axisU)) return false;
    axisV[0] = n[1] * axisU[2] - n[2] * axisU[1];
    axisV[1] = n[2] * axisU[0] - n[0] * axisU[2];
    axisV[2] = n[0] * axisU[1] - n[1] * axisU[0];
    return Norm3(axisV);
}

static float MeshExtent(const CSpeedTreeRT::SGeometry::SIndexed& src)
{
    if (!src.m_pCoords || src.m_usVertexCount == 0) return 0.f;
    float minv[3] = { 1e9f, 1e9f, 1e9f };
    float maxv[3] = { -1e9f, -1e9f, -1e9f };
    for (unsigned short i = 0; i < src.m_usVertexCount; ++i)
    {
        const float* c = src.m_pCoords + i * 3;
        for (int k = 0; k < 3; ++k)
        {
            if (c[k] < minv[k]) minv[k] = c[k];
            if (c[k] > maxv[k]) maxv[k] = c[k];
        }
    }
    float dx = maxv[0] - minv[0];
    float dy = maxv[1] - minv[1];
    float dz = maxv[2] - minv[2];
    float m = dx > dy ? dx : dy;
    return m > dz ? m : dz;
}

// Camera billboards bake one azimuth for every card. Each leaf already has an
// authored tangent/binormal (branch direction), so the card is rebuilt in that
// plane. Needle cards (long and thin) also get a 90-degree twin so they stay
// visible when the orbit looks along the first card.
static void EmitLeafCard(FILE* f, int& count, const float* center, const float local[][2], const float* uv,
    const float* axisU, const float* axisV, float nx, float ny, float nz)
{
    const int corner[6] = { 0, 1, 2, 0, 2, 3 };
    int id[4];
    for (int k = 0; k < 4; ++k)
    {
        float x = center[0] + axisU[0] * local[k][0] + axisV[0] * local[k][1];
        float y = center[1] + axisU[1] * local[k][0] + axisV[1] * local[k][1];
        float z = center[2] + axisU[2] * local[k][0] + axisV[2] * local[k][1];
        WriteVert(f, count, x, y, z, nx, ny, nz, uv[k * 2], uv[k * 2 + 1]);
        id[k] = count;
    }
    fprintf(f, "f %d/%d/%d %d/%d/%d %d/%d/%d\n", id[corner[0]], id[corner[0]], id[corner[0]], id[corner[1]], id[corner[1]], id[corner[1]], id[corner[2]], id[corner[2]], id[corner[2]]);
    fprintf(f, "f %d/%d/%d %d/%d/%d %d/%d/%d\n", id[corner[3]], id[corner[3]], id[corner[3]], id[corner[4]], id[corner[4]], id[corner[4]], id[corner[5]], id[corner[5]], id[corner[5]]);
}

static void EmitLeaves(FILE* f, int& count, const char* material, const CSpeedTreeRT::SGeometry::SLeaf& leaf, float maxEdge)
{
    if (!leaf.m_bIsActive || leaf.m_usLeafCount == 0) return;
    if (!leaf.m_pCenterCoords || !leaf.m_pLeafMapCoords || !leaf.m_pLeafMapTexCoords) return;
    fprintf(f, "usemtl %s\n", material);
    for (unsigned short i = 0; i < leaf.m_usLeafCount; ++i)
    {
        const float* center = leaf.m_pCenterCoords + i * 3;
        const float* corners = leaf.m_pLeafMapCoords[i];
        const float* uv = leaf.m_pLeafMapTexCoords[i];
        if (!corners || !uv) continue;
        float c[4][3];
        for (int k = 0; k < 4; ++k)
        {
            c[k][0] = corners[k * 4];
            c[k][1] = corners[k * 4 + 1];
            c[k][2] = corners[k * 4 + 2];
        }
        float edgeW[3] = { c[1][0] - c[0][0], c[1][1] - c[0][1], c[1][2] - c[0][2] };
        float edgeH[3] = { c[3][0] - c[0][0], c[3][1] - c[0][1], c[3][2] - c[0][2] };
        float lenW = Len3(edgeW);
        float lenH = Len3(edgeH);
        float nx = 0.f, ny = 1.f, nz = 0.f;
        if (leaf.m_pNormals)
        {
            nx = leaf.m_pNormals[i * 3];
            ny = leaf.m_pNormals[i * 3 + 1];
            nz = leaf.m_pNormals[i * 3 + 2];
        }
        float axisU[3] = { 1.f, 0.f, 0.f };
        float axisV[3] = { 0.f, 0.f, 1.f };
        bool framed = false;
        if (leaf.m_pTangents && leaf.m_pBinormals && lenW > 1e-5f && lenH > 1e-5f)
        {
            axisU[0] = leaf.m_pTangents[i * 3];
            axisU[1] = leaf.m_pTangents[i * 3 + 1];
            axisU[2] = leaf.m_pTangents[i * 3 + 2];
            axisV[0] = leaf.m_pBinormals[i * 3];
            axisV[1] = leaf.m_pBinormals[i * 3 + 1];
            axisV[2] = leaf.m_pBinormals[i * 3 + 2];
            framed = Norm3(axisU) && Norm3(axisV);
            if (framed)
            {
                float cx = axisU[1] * axisV[2] - axisU[2] * axisV[1];
                float cy = axisU[2] * axisV[0] - axisU[0] * axisV[2];
                float cz = axisU[0] * axisV[1] - axisU[1] * axisV[0];
                if (sqrtf(cx * cx + cy * cy + cz * cz) < 0.2f) framed = false;
            }
        }
        if (!framed) framed = FrameFromNormal(nx, ny, nz, axisU, axisV);
        if (!framed)
        {
            if (lenW < 1e-5f || lenH < 1e-5f) continue;
            axisU[0] = edgeW[0] / lenW; axisU[1] = edgeW[1] / lenW; axisU[2] = edgeW[2] / lenW;
            axisV[0] = edgeH[0] / lenH; axisV[1] = edgeH[1] / lenH; axisV[2] = edgeH[2] / lenH;
        }
        if (lenW < 1e-5f || lenH < 1e-5f) continue;
        if (maxEdge > 0.f && (lenW > maxEdge || lenH > maxEdge)) continue;
        float axisWn[3] = { edgeW[0] / lenW, edgeW[1] / lenW, edgeW[2] / lenW };
        float axisHn[3] = { edgeH[0] / lenH, edgeH[1] / lenH, edgeH[2] / lenH };
        float local[4][2];
        for (int k = 0; k < 4; ++k)
        {
            local[k][0] = Dot3(c[k], axisWn);
            local[k][1] = Dot3(c[k], axisHn);
        }
        EmitLeafCard(f, count, center, local, uv, axisU, axisV, nx, ny, nz);
        float aspect = lenW > lenH ? lenW / lenH : lenH / lenW;
        if (framed && aspect >= 2.2f)
        {
            float crossU[3] = { axisV[0], axisV[1], axisV[2] };
            float crossV[3] = { -axisU[0], -axisU[1], -axisU[2] };
            EmitLeafCard(f, count, center, local, uv, crossU, crossV, nx, ny, nz);
        }
    }
}

extern "C" __declspec(dllexport) int GweExportSpt(const wchar_t* sptPath, const wchar_t* objPath)
{
    if (!sptPath || !objPath) return 1;
    char spt[4096];
    char obj[4096];
    if (WideCharToMultiByte(CP_ACP, 0, sptPath, -1, spt, 4096, NULL, NULL) <= 0) return 1;
    if (WideCharToMultiByte(CP_ACP, 0, objPath, -1, obj, 4096, NULL, NULL) <= 0) return 1;

    CSpeedTreeRT* tree = new CSpeedTreeRT();
    if (!tree->LoadTree(spt))
    {
        delete tree;
        return 2;
    }
    tree->SetBranchLightingMethod(CSpeedTreeRT::LIGHT_DYNAMIC);
    tree->SetLeafLightingMethod(CSpeedTreeRT::LIGHT_DYNAMIC);
    tree->SetFrondLightingMethod(CSpeedTreeRT::LIGHT_DYNAMIC);
    tree->SetBranchWindMethod(CSpeedTreeRT::WIND_NONE);
    tree->SetLeafWindMethod(CSpeedTreeRT::WIND_NONE);
    tree->SetFrondWindMethod(CSpeedTreeRT::WIND_NONE);
    tree->SetNumLeafRockingGroups(1);
    if (!tree->Compute(NULL, 1, true))
    {
        delete tree;
        return 3;
    }
    CSpeedTreeRT::SetDropToBillboard(false);
    tree->SetLeafRockingState(false);
    tree->SetLodLevel(1.0f);

    CSpeedTreeRT::SGeometry geo;
    tree->GetGeometry(geo, SpeedTree_BranchGeometry | SpeedTree_FrondGeometry | SpeedTree_LeafGeometry);

    CSpeedTreeRT::STextures tex;
    tree->GetTextures(tex);
    std::string composite = TexName(tex.m_pCompositeFilename);
    std::string branch = TexName(tex.m_pBranchTextureFilename);
    if (branch.empty()) branch = composite;
    std::string frond = composite;
    if (frond.empty() && tex.m_uiFrondTextureCount > 0) frond = TexName(tex.m_pFrondTextureFilenames[0]);
    std::string leaf = composite;
    if (leaf.empty() && tex.m_uiLeafTextureCount > 0) leaf = TexName(tex.m_pLeafTextureFilenames[0]);

    FILE* f = NULL;
    if (fopen_s(&f, obj, "wb") != 0 || !f)
    {
        delete tree;
        return 4;
    }
    fprintf(f, "# gwe speedtree rt 1.6\n");
    int count = 0;
    std::string branchMat = branch.empty() ? "branch" : ("branch|" + branch);
    std::string frondMat = frond.empty() ? "frond" : ("frond|" + frond);
    std::string leafMat = leaf.empty() ? "leaf" : ("leaf|" + leaf);
    EmitIndexed(f, count, branchMat.c_str(), geo.m_sBranches);
    EmitIndexed(f, count, frondMat.c_str(), geo.m_sFronds);
    float extent = MeshExtent(geo.m_sBranches);
    float frondExtent = MeshExtent(geo.m_sFronds);
    if (frondExtent > extent) extent = frondExtent;
    float maxEdge = extent > 0.01f ? extent * 0.45f : 0.f;
    EmitLeaves(f, count, leafMat.c_str(), geo.m_sLeaves0, maxEdge);
    EmitLeaves(f, count, leafMat.c_str(), geo.m_sLeaves1, maxEdge);
    fclose(f);
    delete tree;
    return count > 0 ? 0 : 5;
}
