#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Công cụ Editor: dựng nhanh bộ tay nền "BaseArms" từ object *Anims của một item
/// (ví dụ LighterAnims). ĐẶT FILE NÀY TRONG MỘT THƯ MỤC TÊN "Editor"
/// (ví dụ Assets/Possession/Editor/BaseArmsSetup.cs).
///
/// Cách dùng: trong Hierarchy chọn LighterAnims -> menu Tools > Possession >
/// Create BaseArms From Selected Item Anims.
/// </summary>
public static class BaseArmsSetup
{
    private const string OutputFolder = "Assets/Possession";

    private static readonly string[] HideObjectNames =
    {
        "Flame", "Spark", "Flame Light", "Spark Light"
    };

    [MenuItem("Tools/Possession/Create BaseArms From Selected Item Anims")]
    private static void CreateBaseArms()
    {
        GameObject source = Selection.activeGameObject;
        if (source == null || source.GetComponent<Animator>() == null)
        {
            EditorUtility.DisplayDialog("BaseArms",
                "Hãy chọn object *Anims của item (ví dụ LighterAnims, có component Animator) trong Hierarchy.", "OK");
            return;
        }

        // LighterAnims -> LighterItem -> HandsHolder
        Transform itemRoot = source.transform.parent;
        Transform holder = itemRoot != null && itemRoot.parent != null ? itemRoot.parent : itemRoot;
        if (holder == null)
        {
            EditorUtility.DisplayDialog("BaseArms", "Không tìm thấy HandsHolder (cha của item).", "OK");
            return;
        }

        GameObject copy = Object.Instantiate(source, holder);
        copy.name = "BaseArms";
        copy.SetActive(true);
        Undo.RegisterCreatedObjectUndo(copy, "Create BaseArms");

        // Ẩn phần riêng của item (mesh + hiệu ứng lửa).
        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "Lighter") r.gameObject.SetActive(false);
        }
        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
        {
            if (System.Array.IndexOf(HideObjectNames, t.name) >= 0)
                t.gameObject.SetActive(false);
        }

        // Cảnh báo nếu object gốc có script khác ngoài Animator (có thể là script riêng của item).
        foreach (Component c in copy.GetComponents<Component>())
        {
            if (c is Transform || c is Animator) continue;
            Debug.LogWarning($"[BaseArms] '{c.GetType().Name}' được copy từ {source.name}. Kiểm tra xem bộ tay nền có cần script này không.", copy);
        }

        // Animator Controller 1 state idle + clip idle rỗng (bạn tự key pose 2 tay).
        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets", "Possession");

        var clip = new AnimationClip { name = "BaseArms_Idle" };
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        string clipPath = AssetDatabase.GenerateUniqueAssetPath($"{OutputFolder}/BaseArms_Idle.anim");
        AssetDatabase.CreateAsset(clip, clipPath);

        string controllerPath = AssetDatabase.GenerateUniqueAssetPath($"{OutputFolder}/BaseArms.controller");
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idle = sm.AddState("Idle");
        idle.motion = clip;
        sm.defaultState = idle;
        AssetDatabase.SaveAssets();

        Animator animator = copy.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        // Gắn BaseArmsController và điền sẵn bone tay phải.
        BaseArmsController ctrl = copy.GetComponent<BaseArmsController>();
        if (ctrl == null) ctrl = copy.AddComponent<BaseArmsController>();
        ctrl.animator = animator;

        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "upper_arm.R")
            {
                ctrl.rightArmBones = new[] { t };
                break;
            }
        }

        EditorSceneManager.MarkSceneDirty(copy.scene);
        Selection.activeGameObject = copy;
        EditorGUIUtility.PingObject(copy);

        Debug.Log("[BaseArms] Đã tạo xong. Bước còn lại: chọn BaseArms, mở Animation window (Ctrl+6), " +
                  "chọn clip BaseArms_Idle, bật Record và xoay upper_arm / forearm / hand của cả hai tay " +
                  "(.L và .R) để tạo pose như ảnh tham khảo, thêm vài keyframe thở nhẹ, bật Loop Time.", copy);
    }
}
#endif