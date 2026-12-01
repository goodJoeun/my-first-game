using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Unity -batchmode -nographics -executeMethod FaceCheck.Run -quit
// 손님 이벤트마다 신분증 사진(실사 얼굴 + 점·흉터·안경)을 만들어 Logs/faces/{이벤트}.png 와 한 장짜리 모음 Logs/faces.png 로 저장한다.
// 로그: FACECHECK missing=… (실사 사진이 없는 얼굴) made=…
public static class FaceCheck
{
    [MenuItem("Tools/손님 모델/신분증 사진 확인")]
    public static void Run()
    {
        var repo = new DataRepository();
        repo.Load();
        Directory.CreateDirectory("Logs/faces");
        var shots = new List<KeyValuePair<string, Texture2D>>();
        var missing = new SortedSet<string>();
        foreach (var e in repo.Events.Values)
        {
            var card = IdCards.For(e);
            if (card == null || e.appearance == null || string.IsNullOrEmpty(e.appearance.face)) continue;
            if (!IdPhoto.HasPortrait(e.appearance.face)) { missing.Add(e.appearance.face); continue; }
            var tex = IdPhoto.FromPortrait(e, card, IdCards.Glasses(e));
            if (tex == null) { missing.Add(e.appearance.face + "(읽기 불가)"); continue; }
            File.WriteAllBytes("Logs/faces/" + e.id + ".png", tex.EncodeToPNG());
            shots.Add(new KeyValuePair<string, Texture2D>(e.id, tex));
            Debug.Log("FACECHECK " + e.id + " face=" + e.appearance.face + " marks=" + string.Join(",", card.marks ?? new string[0])
                      + " glasses=" + IdCards.Glasses(e) + " old=" + card.old_photo);
        }

        // 모음: 한 줄에 10장
        if (shots.Count > 0)
        {
            int w = shots[0].Value.width, h = shots[0].Value.height, cols = 10, rows = (shots.Count + cols - 1) / cols;
            var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGBA32, false);
            var fill = new Color[sheet.width * sheet.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = Color.white;
            sheet.SetPixels(fill);
            for (int i = 0; i < shots.Count; i++)
                sheet.SetPixels((i % cols) * w, (rows - 1 - i / cols) * h, w, h, shots[i].Value.GetPixels());
            File.WriteAllBytes("Logs/faces.png", sheet.EncodeToPNG());
            File.WriteAllLines("Logs/faces.txt", shots.ConvertAll(s => s.Key));
        }
        Debug.Log("FACECHECK missing=" + string.Join(",", missing) + " made=" + shots.Count);
    }
}
