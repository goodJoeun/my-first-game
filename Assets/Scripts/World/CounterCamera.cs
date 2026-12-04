using UnityEngine;

// 계산대 뒤 고정 시점. 마우스 오른쪽 버튼을 누른 채 끌면 고개를 돌린다.
// 왼쪽 클릭은 UI 버튼과 계산대 위 물건(바코드 찍기)에 쓰기 때문에 시점 조작은 오른쪽 버튼만 쓴다.
// LookAt 으로 정한 방향으로 부드럽게 고개를 돌릴 수도 있다 (계산대 내려다보기, 정면).
public class CounterCamera : MonoBehaviour
{
    public float sensitivity = 3f;
    public float yawLimit = 70f;
    public float pitchMin = -40f;
    public float pitchMax = 20f;
    public float returnSpeed = 0f; // 0 이면 손을 떼도 시선 유지
    public bool locked;            // 손님 부탁을 들어주는 동안: 마우스·Space 로 돌아보지 못한다 (LookAt 만)

    public const float CounterPitch = 15f;
    public const float LockedPitchMax = 60f;   // 계산대 위 물건이 대화창 위로 보이게 내려다보는 각도

    Quaternion baseRot;
    float yaw, pitch;
    bool easing;
    float easeYaw, easePitch;

    public float Pitch { get { return pitch; } }
    public bool LookingDown { get { return (easing ? easePitch : pitch) > CounterPitch * 0.6f; } }

    // Awake: 컴포넌트가 꺼져 있어도 장면을 불러올 때 한 번 불린다. 첫 출근길(1일차)이 Start 전에 이 컴포넌트를 꺼 두므로
    // Start 에서 재면 출근길 전에 카메라가 있던 회전을 기준으로 삼게 된다.
    void Awake() { baseRot = transform.localRotation; }

    // 정한 방향으로 부드럽게 돌아본다. 마우스로 돌리면 멈춘다.
    public void LookAt(float toYaw, float toPitch)
    {
        easeYaw = Mathf.Clamp(toYaw, -yawLimit, yawLimit);
        easePitch = Mathf.Clamp(toPitch, pitchMin, locked ? LockedPitchMax : pitchMax);   // 부탁: 계산대 밑 서랍까지 내려다본다
        easing = true;
    }

    void Update()
    {
        if (Input.GetMouseButton(1) && !locked)
        {
            easing = false;
            yaw = Mathf.Clamp(yaw + Input.GetAxis("Mouse X") * sensitivity, -yawLimit, yawLimit);
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, pitchMin, pitchMax);
        }
        else if (easing)
        {
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f);
            yaw = Mathf.Lerp(yaw, easeYaw, k);
            pitch = Mathf.Lerp(pitch, easePitch, k);
            if (Mathf.Abs(yaw - easeYaw) < 0.05f && Mathf.Abs(pitch - easePitch) < 0.05f) { yaw = easeYaw; pitch = easePitch; easing = false; }
        }
        else if (returnSpeed > 0f)
        {
            yaw = Mathf.MoveTowards(yaw, 0, returnSpeed * Time.deltaTime);
            pitch = Mathf.MoveTowards(pitch, 0, returnSpeed * Time.deltaTime);
        }
        if (Input.GetKeyDown(KeyCode.Space) && !locked) LookAt(0f, 0f);
        transform.localRotation = Quaternion.Euler(0, yaw, 0) * baseRot * Quaternion.Euler(pitch, 0, 0);
    }
}
