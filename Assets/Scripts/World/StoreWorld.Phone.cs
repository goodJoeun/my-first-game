using UnityEngine;

// 계산대 전화기의 움직임. 모양은 편집기의 StorePhone 이 만든다: Phone 아래 Phone_Handset(수화기), Phone_Cord(꼬인 줄), Phone_Lamp(벨 램프).
// 벨이 울리면 수화기가 떨리고 램프가 깜빡인다. 순찰 이상현상 phone_off_hook 은 수화기를 내려 둔다.
public partial class StoreWorld
{
    Transform handset, cordOn, cordOff;
    Vector3 handsetPos;
    Quaternion handsetRot;
    Renderer phoneLamp, phoneLcd;
    MaterialPropertyBlock lampBlock;
    bool handsetOff;

    void SetupPhone()
    {
        if (phone == null) return;
        handset = phone.Find("Phone_Handset");
        cordOn = phone.Find("Phone_Cord");
        cordOff = phone.Find("Phone_CordOff");
        var lamp = phone.Find("Phone_Lamp");
        if (lamp != null) phoneLamp = lamp.GetComponent<Renderer>();
        var lcd = phone.Find("Phone_Lcd");
        if (lcd != null) phoneLcd = lcd.GetComponent<Renderer>();
        if (handset != null) { handsetPos = handset.localPosition; handsetRot = handset.localRotation; }
        lampBlock = new MaterialPropertyBlock();
        HandsetOff(false);
        UpdatePhone();
    }

    // 수화기를 전화기 옆 계산대에 내려놓는다 / 제자리에 올린다
    void HandsetOff(bool off)
    {
        handsetOff = off;
        if (handset == null) return;
        if (off)
        {
            handset.localPosition = new Vector3(0.165f + Random.Range(0f, 0.02f), 0.030f, 0.02f + Random.Range(-0.02f, 0.02f));
            handset.localRotation = Quaternion.Euler(0, Random.Range(-12f, 14f), 180f);   // 뒤집혀 누워 있다
        }
        else
        {
            handset.localPosition = handsetPos;
            handset.localRotation = handsetRot;
        }
        if (cordOn != null) cordOn.gameObject.SetActive(!off);
        if (cordOff != null) cordOff.gameObject.SetActive(off);
    }

    void UpdatePhone()
    {
        if (handset == null || lampBlock == null) return;
        bool beat = phoneRinging && Mathf.Repeat(Time.time, 1.6f) < 0.75f;
        if (!handsetOff)
        {
            float s = beat ? 1f : 0f;
            handset.localPosition = handsetPos + new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Abs(Mathf.Sin(Time.time * 83f)), 0) * (0.0012f * s);
            handset.localRotation = handsetRot * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 77f) * 1.1f * s);
        }
        if (phoneLamp != null)
        {
            bool lit = beat && Mathf.Repeat(Time.time, 0.16f) < 0.09f;
            lampBlock.SetColor("_EmissionColor", lit ? new Color(3.2f, 0.35f, 0.2f) : new Color(0.02f, 0.003f, 0.002f));
            lampBlock.SetColor("_BaseColor", lit ? new Color(1f, 0.35f, 0.25f) : new Color(0.28f, 0.05f, 0.04f));
            phoneLamp.SetPropertyBlock(lampBlock);
        }
        if (phoneLcd != null)
        {
            lampBlock.Clear();
            lampBlock.SetColor("_EmissionColor", Color.white * (blackout ? 0f : phoneRinging ? 1.1f : 0.28f));   // 벨이 울리면 화면이 켜진다
            phoneLcd.SetPropertyBlock(lampBlock);
            lampBlock.Clear();
        }
    }
}
