using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// 소리 크기 설정용 믹서를 만든다 (PLAN_STEAM 6-3, 12-08). 한 번만 돌리면 되고, 만든 파일을 커밋한다.
// Unity -batchmode -nographics -executeMethod MakeMixer.Run -quit
//  → Assets/Resources/Audio/Mixer.mixer: Master 아래 Music·Sfx·Amb 그룹, 네 그룹의 볼륨(dB)을 "Master"·"Music"·"Sfx"·"Amb" 로 내놓는다.
// AudioMixerController 는 에디터 안쪽 클래스라 리플렉션으로 부른다 (에디터의 '그룹 추가'·'Expose to script' 와 같은 함수).
public static class MakeMixer
{
    public const string Path = "Assets/Resources/Audio/Mixer.mixer";
    static readonly string[] Groups = { "Music", "Sfx", "Amb" };
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static Type T(string name)
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = a.GetType(name);
            if (t != null) return t;
        }
        throw new Exception("no type " + name);
    }

    [MenuItem("Tools/Make Mixer")]
    public static void Run()
    {
        try { Make(); }
        catch (Exception e) { Debug.LogError("MAKEMIXER failed " + e); }
    }

    static void Make()
    {
        var ctrlT = T("UnityEditor.Audio.AudioMixerController");
        var groupT = T("UnityEditor.Audio.AudioMixerGroupController");
        var pathT = T("UnityEditor.Audio.AudioGroupParameterPath");
        var exposedT = T("UnityEditor.Audio.ExposedAudioParameter");

        System.IO.Directory.CreateDirectory("Assets/Resources/Audio");
        if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Path) != null) AssetDatabase.DeleteAsset(Path);
        var ctrl = ctrlT.GetMethod("CreateMixerControllerAtPath", All).Invoke(null, new object[] { Path });

        var master = ctrlT.GetProperty("masterGroup", All).GetValue(ctrl);
        var create = ctrlT.GetMethod("CreateNewGroup", All);
        var addChild = ctrlT.GetMethods(All).First(m => m.Name == "AddChildToParent" && m.GetParameters().Length == 2);
        var addExposed = ctrlT.GetMethod("AddExposedParameter", All);
        var volGuid = groupT.GetMethod("GetGUIDForVolume", All);
        var pathCtor = pathT.GetConstructors(All).First(c => c.GetParameters().Length == 2);

        var groups = new object[Groups.Length + 1];
        groups[0] = master;
        for (int i = 0; i < Groups.Length; i++)
        {
            var g = create.Invoke(ctrl, new object[] { Groups[i], false });
            addChild.Invoke(ctrl, new object[] { g, master });
            groups[i + 1] = g;
        }
        // 볼륨을 내놓고 이름을 붙인다
        string[] names = { "Master", "Music", "Sfx", "Amb" };
        for (int i = 0; i < groups.Length; i++)
            addExposed.Invoke(ctrl, new object[] { pathCtor.Invoke(new object[] { groups[i], volGuid.Invoke(groups[i], null) }) });
        var exposedProp = ctrlT.GetProperty("exposedParameters", All);
        var arr = (Array)exposedProp.GetValue(ctrl);
        var guidField = exposedT.GetField("guid", All);
        var nameField = exposedT.GetField("name", All);
        for (int i = 0; i < arr.Length; i++)
        {
            var p = arr.GetValue(i);
            var guid = guidField.GetValue(p);
            for (int k = 0; k < groups.Length; k++)
                if (guid.Equals(volGuid.Invoke(groups[k], null))) nameField.SetValue(p, names[k]);
            arr.SetValue(p, i);
        }
        exposedProp.SetValue(ctrl, arr);
        EditorUtility.SetDirty((UnityEngine.Object)ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 확인: 다시 읽어 그룹과 내놓은 값을 본다
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
        var found = mixer.FindMatchingGroups("");
        float v;
        string got = string.Join(" ", names.Select(n => n + "=" + (mixer.GetFloat(n, out v) ? v.ToString("0.#") : "none")).ToArray());
        Debug.Log("MAKEMIXER groups=" + string.Join(",", found.Select(g => g.name).ToArray()) + " exposed " + got);
    }
}
