using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Атмосфера: темне світло, віньєтка і зерно, ліхтар гравця, мерехтіння, звук.
// Меню Vesper/Atmosphere і Vesper/Audio. Працює з відкритою сценою.
public static class VesperAtmosphereTools
{
    // ------------------------------------------------------------------
    // Шляхи
    // ------------------------------------------------------------------
    private const string ProfilePath = "Assets/Settings/VesperHorrorVolume.asset";
    private const string CultProfilePath = "Assets/Settings/VesperCultPathVolume.asset";
    private const string MadnessProfilePath = "Assets/Settings/VesperMadnessPathVolume.asset";
    private const string AudioPrefabFolder = "Assets/Prefabs/Audio";
    private const string AudioPrefabPath = AudioPrefabFolder + "/AudioManager.prefab";
    private const string PlayerTag = "Player";

    // Типи світла 2D так, як їх зберігає Unity (поле m_LightType)
    private const int LightTypePoint = 3;
    private const int LightTypeGlobal = 4;

    // ------------------------------------------------------------------
    // Налаштування вигляду (можна змінювати)
    // ------------------------------------------------------------------
    private static readonly Color GlobalLightColor = new Color(0.55f, 0.6f, 0.8f, 1f);
    private const float GlobalLightIntensity = 0.2f;

    private static readonly Color FlashlightColor = new Color(1f, 0.9f, 0.7f, 1f);
    private const float FlashlightIntensity = 1.2f;
    private const float FlashlightInnerRadius = 0.5f;
    private const float FlashlightOuterRadius = 6f;
    private const float FlashlightInnerAngle = 40f;
    private const float FlashlightOuterAngle = 75f;

    private const float VignetteIntensity = 0.4f;
    private const float VignetteSmoothness = 0.45f;
    private const float GrainIntensity = 0.25f;
    private const float GrainResponse = 0.8f;

    // ==================================================================
    // Світло і пост-обробка
    // ==================================================================
    [MenuItem("Vesper/Atmosphere/Setup lighting and post-processing (current scene)")]
    public static void SetupLighting()
    {
        Scene scene = SceneManager.GetActiveScene();
        List<string> done = new List<string>();

        // 1. Глобальне світло — темне й холодне
        Light2D global = FindGlobalLight();
        if (global == null)
        {
            GameObject go = new GameObject("Global Light 2D");
            Undo.RegisterCreatedObjectUndo(go, "Vesper: Global Light 2D");
            global = go.AddComponent<Light2D>();
            SetLightInt(global, "m_LightType", LightTypeGlobal);
            done.Add("Global Light 2D");
        }
        Undo.RecordObject(global, "Vesper: глобальне світло");
        global.intensity = GlobalLightIntensity;
        global.color = GlobalLightColor;
        EditorUtility.SetDirty(global);
        done.Add("глобальне світло " + GlobalLightIntensity);

        // 2. Global Volume з віньєткою і зерном
        Volume volume = null;
        foreach (Volume v in FindInScene<Volume>())
        {
            if (v.isGlobal) { volume = v; break; }
        }
        if (volume == null)
        {
            GameObject go = new GameObject("Global Volume");
            Undo.RegisterCreatedObjectUndo(go, "Vesper: Global Volume");
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            done.Add("Global Volume");
        }
        if (volume.sharedProfile == null)
        {
            Undo.RecordObject(volume, "Vesper: профіль");
            volume.sharedProfile = GetOrCreateProfile();
            EditorUtility.SetDirty(volume);
        }
        else
        {
            AddHorrorOverrides(volume.sharedProfile);
        }
        done.Add("віньєтка і зерно");

        // 3. Камера: увімкнути пост-обробку (без неї віньєтки не видно)
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = Undo.AddComponent<UniversalAdditionalCameraData>(cam.gameObject);
            SerializedObject camSo = new SerializedObject(camData);
            SerializedProperty post = camSo.FindProperty("m_RenderPostProcessing");
            if (post != null)
            {
                post.boolValue = true;
                camSo.ApplyModifiedProperties();
                done.Add("Post Processing на камері");
            }
        }
        else
        {
            Debug.LogWarning("Не знайдено камеру з тегом MainCamera — увімкніть Post Processing на камері вручну.");
        }

        // 4. Ліхтар гравця
        GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
        if (player != null)
        {
            PlayerFlashlight flashlightComp = player.GetComponent<PlayerFlashlight>();
            if (flashlightComp == null)
            {
                flashlightComp = Undo.AddComponent<PlayerFlashlight>(player);
            }
            if (flashlightComp.flashlight == null)
            {
                GameObject lightGo = new GameObject("Flashlight");
                Undo.RegisterCreatedObjectUndo(lightGo, "Vesper: ліхтар");
                lightGo.transform.SetParent(player.transform, false);
                Light2D light = lightGo.AddComponent<Light2D>();
                ConfigureFlashlight(light, global);

                Undo.RecordObject(flashlightComp, "Vesper: ліхтар");
                flashlightComp.flashlight = light;
                EditorUtility.SetDirty(flashlightComp);
                done.Add("ліхтар гравця (клавіша F)");
            }
        }
        else
        {
            Debug.LogWarning("У сцені немає об'єкта з тегом Player — ліхтар не додано.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Атмосферу налаштовано: " + string.Join(", ", done.ToArray()) + ". Збережіть сцену (Ctrl+S).");
    }

    [MenuItem("Vesper/Atmosphere/Add flicker to selected lights")]
    public static void AddFlickerToSelection()
    {
        int added = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            if (go.GetComponent<Light2D>() == null || go.GetComponent<LightFlicker>() != null) continue;
            Undo.AddComponent<LightFlicker>(go);
            added++;
        }
        Debug.Log(added > 0
            ? "Мерехтіння додано до " + added + " світильників. Збережіть сцену (Ctrl+S)."
            : "Виділіть у Hierarchy об'єкти з Light 2D (свічки, лампи) і повторіть.");
    }

    // ==================================================================
    // Звук
    // ==================================================================
    [MenuItem("Vesper/Audio/Add Audio Manager to scene")]
    public static void AddAudioManager()
    {
        Scene scene = SceneManager.GetActiveScene();
        List<string> done = new List<string>();

        bool hadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath) != null;
        GameObject prefab = EnsureAudioPrefab();
        if (!hadPrefab) done.Add("префаб " + AudioPrefabPath);

        if (FindInScene<AudioManager>().Count == 0)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Vesper: AudioManager");
            done.Add("AudioManager");
        }

        if (FindInScene<SceneMusic>().Count == 0)
        {
            GameObject go = new GameObject("SceneMusic");
            Undo.RegisterCreatedObjectUndo(go, "Vesper: SceneMusic");
            go.AddComponent<SceneMusic>();
            done.Add("SceneMusic");
        }

        GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
        if (player != null && player.GetComponent<Footsteps>() == null)
        {
            Undo.AddComponent<Footsteps>(player);
            done.Add("Footsteps на гравці");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Звук: " + (done.Count > 0 ? string.Join(", ", done.ToArray()) : "усе вже є")
            + ". Перетягніть звуки в AudioManager (префаб), SceneMusic і Footsteps. Збережіть сцену (Ctrl+S).");
    }

    // Префаб AudioManager (створюється, якщо його ще немає)
    public static GameObject EnsureAudioPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
        return prefab != null ? prefab : CreateAudioPrefab();
    }

    private static GameObject CreateAudioPrefab()
    {
        VesperAnimationTools.EnsureFolder(AudioPrefabFolder);

        GameObject root = new GameObject("AudioManager");
        AudioManager manager = root.AddComponent<AudioManager>();

        // По одному рядку на кожен ігровий звук — лишається перетягнути кліпи
        GameSound[] all = (GameSound[])System.Enum.GetValues(typeof(GameSound));
        manager.sounds = new AudioManager.SoundEntry[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            manager.sounds[i].sound = all[i];
            manager.sounds[i].clips = new AudioClip[0];
            manager.sounds[i].volume = 1f;
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, AudioPrefabPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    // ==================================================================
    // Для інших інструментів (Vesper → Build Levels, Vesper → Story)
    // ==================================================================

    // Точкове 2D-світло (свічка, вікно). flicker — додати мерехтіння (LightFlicker)
    public static Light2D CreatePointLight(Transform parent, string name, Vector3 position, Color color,
                                           float outerRadius, float intensity, bool flicker)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Vesper: " + name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;

        Light2D light = go.AddComponent<Light2D>();
        SerializedObject so = new SerializedObject(light);
        SetInt(so, "m_LightType", LightTypePoint);
        SetFloat(so, "m_Intensity", intensity);
        SetFloat(so, "m_PointLightInnerRadius", Mathf.Min(0.5f, outerRadius * 0.2f));
        SetFloat(so, "m_PointLightOuterRadius", outerRadius);
        SetFloat(so, "m_PointLightInnerAngle", 360f);
        SetFloat(so, "m_PointLightOuterAngle", 360f);
        SerializedProperty colorProp = so.FindProperty("m_Color");
        if (colorProp != null) colorProp.colorValue = color;

        // Світити на ті самі шари, що й глобальне світло
        Light2D global = FindGlobalLight();
        if (global != null)
        {
            SerializedProperty layers = new SerializedObject(global).FindProperty("m_ApplyToSortingLayers");
            if (layers != null) so.CopyFromSerializedProperty(layers);
        }
        so.ApplyModifiedProperties();

        if (flicker) go.AddComponent<LightFlicker>();
        return light;
    }

    // Два глобальні Volume для спотворення сприйняття (шлях культу і шлях божевілля).
    // Їхню вагу (weight) змінює StoryDirector під час гри.
    public static void CreateDistortionVolumes(StoryDirector director)
    {
        if (director == null) return;
        Undo.RecordObject(director, "Vesper: distortion volumes");
        director.cultVolume = CreatePathVolume(director.transform, "Volume_CultPath", CultProfilePath, true);
        director.madnessVolume = CreatePathVolume(director.transform, "Volume_MadnessPath", MadnessProfilePath, false);
        EditorUtility.SetDirty(director);
    }

    private static Volume CreatePathVolume(Transform parent, string name, string profilePath, bool cult)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }
        if (cult) AddCultOverrides(profile);
        else AddMadnessOverrides(profile);

        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name);
        if (existing == null)
        {
            Undo.RegisterCreatedObjectUndo(go, "Vesper: " + name);
            go.transform.SetParent(parent, false);
        }

        Volume volume = go.GetComponent<Volume>();
        if (volume == null) volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.weight = 0f;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(volume);
        return volume;
    }

    // Шлях культу: бліде тепле «святе» світло, кольори вицвітають, яскраве світіння
    private static void AddCultOverrides(VolumeProfile profile)
    {
        ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
        color.postExposure.Override(0.35f);
        color.contrast.Override(-15f);
        color.saturation.Override(-55f);
        color.colorFilter.Override(new Color(1f, 0.95f, 0.82f, 1f));
        EditorUtility.SetDirty(color);

        Bloom bloom = GetOrAdd<Bloom>(profile);
        bloom.threshold.Override(0.7f);
        bloom.intensity.Override(1.2f);
        bloom.tint.Override(new Color(1f, 0.9f, 0.7f, 1f));
        EditorUtility.SetDirty(bloom);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    // Шлях божевілля: червоні різкі кольори, «двоїться» по краях, екран вигинається
    private static void AddMadnessOverrides(VolumeProfile profile)
    {
        ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
        color.contrast.Override(35f);
        color.saturation.Override(25f);
        color.colorFilter.Override(new Color(1f, 0.55f, 0.5f, 1f));
        EditorUtility.SetDirty(color);

        ChromaticAberration aberration = GetOrAdd<ChromaticAberration>(profile);
        aberration.intensity.Override(0.7f);
        EditorUtility.SetDirty(aberration);

        LensDistortion lens = GetOrAdd<LensDistortion>(profile);
        lens.intensity.Override(-0.3f);
        EditorUtility.SetDirty(lens);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T component))
        {
            component = profile.Add<T>(false);
            AddSubAsset(component, profile);
        }
        return component;
    }

    // ==================================================================
    // Допоміжні методи
    // ==================================================================
    private static Light2D FindGlobalLight()
    {
        foreach (Light2D light in FindInScene<Light2D>())
        {
            if (GetLightInt(light, "m_LightType") == LightTypeGlobal) return light;
        }
        return null;
    }

    // Ліхтар: вузький конус попереду гравця.
    // Поля задаються через SerializedObject — так само, як їх змінює Inspector.
    private static void ConfigureFlashlight(Light2D light, Light2D global)
    {
        SerializedObject so = new SerializedObject(light);
        SetInt(so, "m_LightType", LightTypePoint);
        SetFloat(so, "m_Intensity", FlashlightIntensity);
        SetFloat(so, "m_PointLightInnerRadius", FlashlightInnerRadius);
        SetFloat(so, "m_PointLightOuterRadius", FlashlightOuterRadius);
        SetFloat(so, "m_PointLightInnerAngle", FlashlightInnerAngle);
        SetFloat(so, "m_PointLightOuterAngle", FlashlightOuterAngle);
        SerializedProperty color = so.FindProperty("m_Color");
        if (color != null) color.colorValue = FlashlightColor;

        // Світити на ті самі шари, що й глобальне світло
        if (global != null)
        {
            SerializedObject globalSo = new SerializedObject(global);
            SerializedProperty layers = globalSo.FindProperty("m_ApplyToSortingLayers");
            if (layers != null) so.CopyFromSerializedProperty(layers);
        }
        so.ApplyModifiedProperties();
    }

    private static VolumeProfile GetOrCreateProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }
        AddHorrorOverrides(profile);
        return profile;
    }

    // Віньєтка (темні краї екрана) і слабке зерно плівки
    private static void AddHorrorOverrides(VolumeProfile profile)
    {
        bool isAsset = AssetDatabase.Contains(profile);

        if (!profile.TryGet(out Vignette vignette))
        {
            vignette = profile.Add<Vignette>(false);
            if (isAsset) AddSubAsset(vignette, profile);
        }
        vignette.intensity.Override(VignetteIntensity);
        vignette.smoothness.Override(VignetteSmoothness);
        vignette.color.Override(Color.black);
        EditorUtility.SetDirty(vignette);

        if (!profile.TryGet(out FilmGrain grain))
        {
            grain = profile.Add<FilmGrain>(false);
            if (isAsset) AddSubAsset(grain, profile);
        }
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(GrainIntensity);
        grain.response.Override(GrainResponse);
        EditorUtility.SetDirty(grain);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    // Так само зберігає ефекти профілю сам Unity (як вкладені об'єкти файлу профілю)
    private static void AddSubAsset(Object component, Object asset)
    {
        component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(component, asset);
    }

    private static int GetLightInt(Light2D light, string field)
    {
        SerializedProperty prop = new SerializedObject(light).FindProperty(field);
        return prop != null ? prop.intValue : -1;
    }

    private static void SetLightInt(Light2D light, string field, int value)
    {
        SerializedObject so = new SerializedObject(light);
        SetInt(so, field, value);
        so.ApplyModifiedProperties();
    }

    private static void SetInt(SerializedObject so, string field, int value)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop != null) prop.intValue = value;
        else Debug.LogWarning("Не знайдено поле " + field + " у " + so.targetObject.GetType().Name);
    }

    private static void SetFloat(SerializedObject so, string field, float value)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop != null) prop.floatValue = value;
        else Debug.LogWarning("Не знайдено поле " + field + " у " + so.targetObject.GetType().Name);
    }

    private static List<T> FindInScene<T>() where T : Component
    {
        List<T> result = new List<T>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            result.AddRange(root.GetComponentsInChildren<T>(true));
        }
        return result;
    }
}
