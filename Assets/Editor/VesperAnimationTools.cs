using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Інструменти для швидкого створення AnimationClip зі спрайт-листів
public static class VesperAnimationTools
{
    // Папка, куди зберігаються всі згенеровані анімації
    public const string OutputRoot = "Assets/Animations/Generated";

    // Витягує число в кінці імені (наприклад "Sheet4_10" -> 10), або -1
    private static int TrailingNumber(string name)
    {
        Match m = Regex.Match(name, @"(\d+)$");
        if (!m.Success) return -1;
        int n;
        return int.TryParse(m.Groups[1].Value, out n) ? n : -1;
    }

    // Натуральне порівняння імен: "_2" іде перед "_10"
    private static int NaturalCompare(string a, string b)
    {
        int na = TrailingNumber(a);
        int nb = TrailingNumber(b);
        if (na >= 0 && nb >= 0)
        {
            // Спочатку порівнюємо частину імені без числа
            string pa = Regex.Replace(a, @"\d+$", "");
            string pb = Regex.Replace(b, @"\d+$", "");
            int c = string.CompareOrdinal(pa, pb);
            if (c != 0) return c;
            return na.CompareTo(nb);
        }
        return string.CompareOrdinal(a, b);
    }

    // Завантажує всі спрайти з текстури у правильному порядку
    public static Sprite[] LoadSpritesSorted(string texturePath)
    {
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
        System.Array.Sort(sprites, (x, y) => NaturalCompare(x.name, y.name));
        return sprites;
    }

    // Створює вкладені папки, якщо їх ще немає
    public static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string parent = Path.GetDirectoryName(folderPath).Replace("\\", "/");
        string name = Path.GetFileName(folderPath);
        if (string.IsNullOrEmpty(parent)) return;

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    // Створює або оновлює анімацію зі спрайтів
    public static AnimationClip CreateOrUpdateClip(Sprite[] frames, string assetPath, float fps, bool loop)
    {
        if (frames == null || frames.Length == 0)
        {
            Debug.LogWarning("Немає кадрів для анімації: " + assetPath);
            return null;
        }

        EnsureFolder(Path.GetDirectoryName(assetPath).Replace("\\", "/"));

        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");

        // Якщо кліп уже є - використовуємо його, щоб не змінився GUID
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        if (clip != null)
        {
            AnimationUtility.SetObjectReferenceCurve(clip, binding, null);
        }
        else
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, assetPath);
        }

        clip.frameRate = fps;

        // Ключі: по одному на кадр + один зайвий у кінці з останнім спрайтом
        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe();
            keys[i].time = i / fps;
            keys[i].value = frames[i];
        }
        keys[frames.Length] = new ObjectReferenceKeyframe();
        keys[frames.Length].time = frames.Length / fps;
        keys[frames.Length].value = frames[frames.Length - 1];

        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        // Зациклення
        AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, s);

        EditorUtility.SetDirty(clip);
        return clip;
    }

    // Робить ім'я кліпа з імені текстури: "X-Sheet4" -> "X", "X-Sheet6 1" -> "X_1"
    public static string ClipNameFromTexture(string textureName)
    {
        string name = textureName;
        Match m = Regex.Match(name, @"-Sheet\d+(?: (\d+))?$");
        if (m.Success)
        {
            string suffix = m.Groups[1].Success ? "_" + m.Groups[1].Value : "";
            name = name.Substring(0, m.Index) + suffix;
        }
        return name;
    }

    // Вгадує, чи анімація має бути зациклена
    public static bool GuessLoop(string name)
    {
        string n = name.ToLower();
        string[] once = { "attack", "punch", "death", "die", "hit", "pick", "taking", "shoot", "reload" };
        string[] looped = { "idle", "walk", "run", "move" };

        if (once.Any(w => n.Contains(w))) return false;
        if (looped.Any(w => n.Contains(w))) return true;
        return true;
    }

    // Вгадує швидкість кадрів
    public static float GuessFps(bool loop)
    {
        return loop ? 10f : 12f;
    }

    // ---------- Меню: кліпи з виділених спрайт-листів ----------

    [MenuItem("Vesper/Create clips from selected sprite sheets")]
    public static void CreateClipsFromSelected()
    {
        List<Object> created = new List<Object>();

        foreach (Texture2D texture in Selection.GetFiltered<Texture2D>(SelectionMode.Assets))
        {
            string path = AssetDatabase.GetAssetPath(texture);
            Sprite[] frames = LoadSpritesSorted(path);
            string name = ClipNameFromTexture(texture.name);
            bool loop = GuessLoop(name);

            AnimationClip clip = CreateOrUpdateClip(frames, OutputRoot + "/" + name + ".anim", GuessFps(loop), loop);
            if (clip != null) created.Add(clip);
        }

        AssetDatabase.SaveAssets();

        if (created.Count > 0)
        {
            Selection.objects = created.ToArray();
            EditorGUIUtility.PingObject(created[0]);
        }
        Debug.Log("Створено/оновлено анімацій: " + created.Count);
    }

    [MenuItem("Vesper/Create clips from selected sprite sheets", true)]
    public static bool CreateClipsFromSelectedValidate()
    {
        return Selection.GetFiltered<Texture2D>(SelectionMode.Assets).Length > 0;
    }

    // ---------- Меню: один кліп з виділених кадрів (катсцена) ----------

    [MenuItem("Vesper/Create one clip from selected sprites (cutscene)")]
    public static void CreateCutsceneClip()
    {
        // Збираємо пари (ім'я, спрайти), щоб відсортувати за іменем
        List<KeyValuePair<string, Sprite[]>> items = new List<KeyValuePair<string, Sprite[]>>();

        foreach (Object obj in Selection.GetFiltered<Object>(SelectionMode.Assets))
        {
            if (obj is Sprite)
            {
                items.Add(new KeyValuePair<string, Sprite[]>(obj.name, new Sprite[] { (Sprite)obj }));
            }
            else if (obj is Texture2D)
            {
                Sprite[] sprites = LoadSpritesSorted(AssetDatabase.GetAssetPath(obj));
                items.Add(new KeyValuePair<string, Sprite[]>(obj.name, sprites));
            }
        }

        items.Sort((a, b) => NaturalCompare(a.Key, b.Key));

        List<Sprite> frames = new List<Sprite>();
        foreach (var item in items) frames.AddRange(item.Value);

        if (frames.Count == 0)
        {
            Debug.LogWarning("Не знайдено спрайтів у виділенні.");
            return;
        }

        // Ім'я беремо з першого елемента, прибираючи цифри і підкреслення в кінці
        string baseName = Regex.Replace(items[0].Key, @"[\d_]+$", "");
        if (string.IsNullOrEmpty(baseName)) baseName = "Cutscene";

        string path = OutputRoot + "/Cutscenes/" + baseName + "_sequence.anim";
        AnimationClip clip = CreateOrUpdateClip(frames.ToArray(), path, 10f, false);

        AssetDatabase.SaveAssets();

        if (clip != null)
        {
            Selection.objects = new Object[] { clip };
            EditorGUIUtility.PingObject(clip);
            Debug.Log("Створено анімацію катсцени (" + frames.Count + " кадрів): " + path);
        }
    }

    [MenuItem("Vesper/Create one clip from selected sprites (cutscene)", true)]
    public static bool CreateCutsceneClipValidate()
    {
        int textures = Selection.GetFiltered<Texture2D>(SelectionMode.Assets).Length;
        int sprites = Selection.GetFiltered<Sprite>(SelectionMode.Assets).Length;
        return textures >= 1 || sprites >= 2;
    }
}
