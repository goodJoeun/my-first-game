using UnityEngine;

// 계산대 뒤 고정 시점. 마우스를 화면 왼쪽·오른쪽 끝으로 가져가면 그쪽으로 고개를 돌린다 (끝에 가까울수록 빠르게).
// 왼쪽 클릭은 UI 버튼과 계산대 위 물건(바코드 찍기)에 쓰므로 커서는 늘 보인다. 버튼·패널 위에서는 돌지 않는다.
// 오른쪽 버튼을 누른 채 끌어도 돌아본다 (위아래도). LookAt 으로 정한 방향으로 부드럽게 고개를 돌릴 수도 있다.
public class CounterCamera : MonoBehaviour
{
    public float sensitivity = 3f;
    public float yawLimit = 70f;
    public float pitchMin = -40f;
    public float pitchMax = 20f;
    public float returnSpeed = 0f; // 0 이면 손을 떼도 시선 유지
    public bool locked;            // 손님 부탁을 들어주는 동안: 마우스·Space 로 돌아보지 못한다 (LookAt 만)

    // 화면 가장자리로 돌아보기: 화면 너비에서 양쪽 band 만큼이 돌리는 자리. 맨 끝에서 edgeSpeed 도/초.
    public float edgeBand = 0.07f;
    public float edgeSpeed = 85f;
    public static bool EdgeBlocked;   // 수칙 노트·신분증·전화기처럼 화면을 덮는 창이 열려 있다 (GameController 가 정한다)

    public const float CounterPitch = 15f;
    public const float LockedPitchMax = 60f;   // 계산대 위 물건이 대화창 위로 보이게 내려다보는 각도

    Quaternion baseRot;
    float yaw, pitch, edgeVel;
    bool easing;
    float easeYaw, easePitch;

    public float Pitch { get { return pitch; } }
    public bool LookingDown { get { return (easing ? easePitch : pitch) > CounterPitch * 0.6f; } }

    // 계산대 뒤 눈높이. 1.62m 에서는 키 1.74m 손님의 정수리가 출입문 위 벽시계(2.62m)에 닿아 시계(단서)를 가렸다 (PLAN_POLISH 3-2).
    // 눈을 조금 올리면 가까운 머리는 많이, 먼 시계는 조금 내려가서 둘 사이가 1.5도쯤 벌어진다. 계산대 위도 더 잘 보인다.
    public const float EyeY = 1.68f;
    public static readonly Vector3 Home = new Vector3(0f, EyeY, -0.9f);
    public static readonly Vector3 HomeLook = new Vector3(0f, 1.08f, 2.4f);

    // Awake: 컴포넌트가 꺼져 있어도 장면을 불러올 때 한 번 불린다. 첫 출근길(1일차)이 Start 전에 이 컴포넌트를 꺼 두므로
    // Start 에서 재면 출근길 전에 카메라가 있던 회전을 기준으로 삼게 된다.
    void Awake()
    {
        // 예전에 지은 장면(눈높이 1.62m)도 같은 시점이 되게 (SceneBuilder 와 같은 값)
        var p = transform.position;
        if (transform.parent == null && Mathf.Abs(p.x) < 0.01f && Mathf.Abs(p.z - Home.z) < 0.01f)
        {
            transform.position = Home;
            transform.rotation = Quaternion.LookRotation(HomeLook - Home);
        }
        baseRot = transform.localRotation;
    }

    // 정한 방향으로 부드럽게 돌아본다. 마우스로 돌리면 멈춘다.
    public void LookAt(float toYaw, float toPitch)
    {
        easeYaw = Mathf.Clamp(toYaw, -yawLimit, yawLimit);
        easePitch = Mathf.Clamp(toPitch, pitchMin, locked ? LockedPitchMax : pitchMax);   // 부탁: 계산대 밑 서랍까지 내려다본다
        easing = true;
    }

    // 커서가 화면 가장자리에 있으면 -1(왼쪽)~+1(오른쪽). 창 밖·버튼 위·다른 창이 열렸을 때는 0.
    float EdgeInput()
    {
        if (locked || EdgeBlocked || Ui.PointerOnUi || !Application.isFocused || Cursor.lockState == CursorLockMode.Locked) return 0f;
        var m = Input.mousePosition;
        float w = Screen.width, h = Screen.height;
        if (m.x < 0f || m.x > w || m.y < 0f || m.y > h) return 0f;   // 창 밖 (편집기의 다른 창으로 가는 중)
        float band = Mathf.Max(24f, w * edgeBand);
        float t = 0f;
        if (m.x < band) t = -(1f - m.x / band);
        else if (m.x > w - band) t = 1f - (w - m.x) / band;
        return Mathf.Sign(t) * t * t;   // 끝에 가까울수록 빨리
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        // 가장자리 속도는 부드럽게 붙고 떨어진다 (멈출 때 덜컥하지 않게)
        edgeVel = Mathf.MoveTowards(edgeVel, EdgeInput() * edgeSpeed, edgeSpeed * 6f * dt);
        if (Input.GetMouseButton(1) && !locked)
        {
            easing = false;
            yaw = Mathf.Clamp(yaw + Input.GetAxis("Mouse X") * sensitivity, -yawLimit, yawLimit);
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, pitchMin, pitchMax);
        }
        else if (Mathf.Abs(edgeVel) > 0.01f && !locked)
        {
            easing = false;
            yaw = Mathf.Clamp(yaw + edgeVel * dt, -yawLimit, yawLimit);
        }
        else if (easing)
        {
            float k = 1f - Mathf.Exp(-dt * 7f);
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
