using UnityEditor;

// 실사 얼굴 사진(Assets/Resources/Faces/*.png)은 신분증 사진을 만들 때 픽셀을 읽고 점·흉터를 그려 넣으므로
// 읽기 가능·밉맵 없이 들여온다 (IdPhoto.FromPortrait). GetPixelBilinear 는 BC7 도 읽는다.
// 3D 손님 텍스처(Assets/Resources/Characters/*_tex.jpg)는 계산대에서 얼굴이 작게 보이므로 고품질 압축과 비등방 필터를 쓴다.
public class FaceImport : AssetPostprocessor
{
    public override uint GetVersion() { return 6; }   // 설정을 바꾸면 올린다 (텍스처를 다시 들여온다)

    void OnPreprocessTexture()
    {
        var t = (TextureImporter)assetImporter;
        if (assetPath.StartsWith("Assets/Resources/Characters/"))
        {
            t.textureType = TextureImporterType.Default;
            // 질감 지도(maps.py 의 _nrm, _msk)는 색이 아니라 값이다
            t.sRGBTexture = !(assetPath.EndsWith("_nrm.jpg") || assetPath.EndsWith("_msk.jpg"));
            // 덧칠 지도(dress.py 의 _ov_)만 알파를 쓴다 (덧칠 세기)
            t.alphaSource = assetPath.Contains("_ov_") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.anisoLevel = 8;
            t.mipMapBias = -0.5f;   // 먼 얼굴이 뭉개지지 않게 한 단계 선명한 밉맵 쪽으로
            // 감은 눈 그림(lidtex.py 의 _lid): 두 눈이 한 장에 나란히 있어 칸 밖을 되풀이하면 안 된다
            if (assetPath.EndsWith("_lid.jpg")) t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            // 노멀 맵은 1024 로 (12-11): 2048 과 계산대 화면이 거의 같고 빌드가 약 80MB 준다
            t.maxTextureSize = assetPath.EndsWith("_nrm.jpg") ? 1024 : 2048;
            return;
        }
        if (assetPath.StartsWith("Assets/Art/Products/"))   // 상품 포장 아틀라스·간판: 글자가 읽히게 크게, 비스듬히 봐도 선명하게
        {
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.anisoLevel = 8;
            t.mipMapBias = -0.4f;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            return;
        }
        if (assetPath.StartsWith("Assets/Resources/Footprints/"))
        {
            t.alphaIsTransparency = true;
            t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.anisoLevel = 8;
            t.mipmapEnabled = true;
            return;
        }
        if (!assetPath.StartsWith("Assets/Resources/Faces/")) return;
        t.textureType = TextureImporterType.Default;
        t.isReadable = true;
        t.mipmapEnabled = false;
        t.npotScale = TextureImporterNPOTScale.None;
        t.textureCompression = TextureImporterCompression.CompressedHQ;   // BC7 (12-11): 무압축의 1/3, 신분증 사진 차이는 눈에 안 띈다
        t.sRGBTexture = true;
        t.alphaSource = TextureImporterAlphaSource.None;
    }
}
