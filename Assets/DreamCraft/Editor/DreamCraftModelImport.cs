using UnityEditor;

namespace DreamCraft.EditorTools
{
    /// <summary>
    /// Resources 폴더의 3D 모델(Kenney 등) 가져오기 설정을 자동으로 맞춰요.
    /// - 카메라/조명/애니메이션은 가져오지 않음
    /// - 장식은 하나로 묶어 그리기(성능) 위해 Read/Write 켜기
    /// </summary>
    public class DreamCraftModelImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.Contains("DreamCraft/Resources/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = true;
            importer.addCollider = false;
        }
    }
}
