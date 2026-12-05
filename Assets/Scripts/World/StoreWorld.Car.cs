using UnityEngine;

// 뒷마당에 세워 둔 차 (PLAN_POLISH 4-4). 예전에는 덮개 씌운 차 모델(Poly Haven)이라 상자처럼 보였다.
// 출근길 버스(StoreWorld.Bus.cs)처럼 모서리가 둥근 상자(RoundMesh)로 짓는다: 낡은 소형 세단, 먼지 앉은 칠.
// 앞이 +x. 이름은 예전과 같은 Prop_Car (Props 아래): 조준 보조 이름과 이상현상 자리(StoreWorld.Outside.CarBounds)가 쓴다.
// 장면에 예전 차가 남아 있으면(장면을 다시 만들기 전) 짓지 않는다.
public partial class StoreWorld
{
    void BuildParkedCar()
    {
        if (propsRoot == null || propsRoot.Find("Prop_Car") != null) return;
        var car = new GameObject("Prop_Car").transform;
        car.SetParent(propsRoot, false);
        car.position = OutsideLayout.CoveredCar;
        car.rotation = Quaternion.identity;

        var paint = BusWorn(null, new Color(0.23f, 0.27f, 0.33f), 0.45f, 0.45f, 0.5f, 0.75f, 0.45f);   // 바랜 남색, 먼지
        var glass = BusLit(new Color(0.035f, 0.04f, 0.05f), 0.9f);
        var plastic = BusLit(new Color(0.06f, 0.06f, 0.065f), 0.25f);
        var rubber = BusLit(new Color(0.03f, 0.03f, 0.032f), 0.2f);
        var steel = BusLit(new Color(0.55f, 0.56f, 0.56f), 0.5f, 0.8f);
        var lamp = BusLit(new Color(0.82f, 0.82f, 0.78f), 0.85f);
        var tail = BusLit(new Color(0.45f, 0.05f, 0.04f), 0.8f);
        var plate = BusLit(new Color(0.86f, 0.86f, 0.82f), 0.3f);
        var under = BusLit(new Color(0.015f, 0.015f, 0.016f), 0.05f);

        BusBox(car, "Car_Shadow", new Vector3(0, 0.003f, 0), new Vector3(4.1f, 0.004f, 1.6f), 0.0015f, under, false);   // 차 밑 그늘 (굽지 않은 물체라 바닥에 붙여 준다)
        BusBox(car, "Car_Body", new Vector3(0, 0.64f, 0), new Vector3(4.3f, 0.56f, 1.72f), 0.17f, paint);
        BusBox(car, "Car_Cabin", new Vector3(-0.25f, 1.15f, 0), new Vector3(2.0f, 0.5f, 1.5f), 0.2f, paint);
        // 앞·뒤 유리: 비스듬한 판
        Slab(car, "Car_Window", new Vector3(1.0f, 1.16f, 0), new Vector3(0.7f, 0.05f, 1.4f), -44f, glass);
        Slab(car, "Car_Window", new Vector3(-1.45f, 1.16f, 0), new Vector3(0.63f, 0.05f, 1.4f), 50f, glass);
        foreach (float s in new[] { -1f, 1f })
        {
            BusBox(car, "Car_Window", new Vector3(-0.25f, 1.17f, s * 0.755f), new Vector3(1.8f, 0.3f, 0.02f), 0.02f, glass);       // 옆 유리
            BusBox(car, "Car_Pillar", new Vector3(-0.25f, 1.17f, s * 0.765f), new Vector3(0.07f, 0.32f, 0.02f), 0.01f, paint);    // 가운데 기둥
            BusBox(car, "Car_Mirror", new Vector3(0.62f, 1.0f, s * 0.93f), new Vector3(0.12f, 0.09f, 0.14f), 0.04f, paint);
            BusBox(car, "Car_Handle", new Vector3(0.15f, 0.86f, s * 0.865f), new Vector3(0.14f, 0.025f, 0.02f), 0.01f, plastic);
            BusBox(car, "Car_Handle", new Vector3(-0.75f, 0.86f, s * 0.865f), new Vector3(0.14f, 0.025f, 0.02f), 0.01f, plastic);
            BusBox(car, "Car_Light", new Vector3(2.15f, 0.78f, s * 0.6f), new Vector3(0.06f, 0.12f, 0.32f), 0.04f, lamp, false);
            BusBox(car, "Car_Light", new Vector3(-2.15f, 0.8f, s * 0.62f), new Vector3(0.06f, 0.14f, 0.26f), 0.04f, tail, false);
            BusBox(car, "Car_Bumper", new Vector3(s * 2.12f, 0.5f, 0), new Vector3(0.16f, 0.22f, 1.74f), 0.08f, plastic);
            BusBox(car, "Car_Plate", new Vector3(s * 2.205f, 0.52f, 0), new Vector3(0.02f, 0.11f, 0.48f), 0.005f, plate, false);
            BusBox(car, "Car_Sill", new Vector3(-0.1f, 0.37f, s * 0.84f), new Vector3(2.2f, 0.06f, 0.06f), 0.025f, plastic);
            foreach (float x in new[] { -1.38f, 1.38f })
            {
                var tyre = Part(PrimitiveType.Cylinder, car, new Vector3(x, 0.31f, s * 0.79f), new Vector3(0.62f, 0.1f, 0.62f), rubber, Color.white);
                tyre.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                tyre.name = "Car_Tyre";
                var hub = Part(PrimitiveType.Cylinder, car, new Vector3(x, 0.31f, s * 0.8f), new Vector3(0.36f, 0.105f, 0.36f), steel, Color.white);
                hub.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                hub.name = "Car_Hub";
                BusBox(car, "Car_Arch", new Vector3(x, 0.66f, s * 0.858f), new Vector3(0.82f, 0.1f, 0.012f), 0.004f, under, false);   // 바퀴 위 그늘
            }
        }
        BusBox(car, "Car_Grille", new Vector3(2.19f, 0.72f, 0), new Vector3(0.04f, 0.12f, 0.7f), 0.02f, plastic);
        var col = car.gameObject.AddComponent<BoxCollider>();   // 순찰 때 지나가지 못하게, 조준 보조가 잡게
        col.center = new Vector3(0, 0.72f, 0);
        col.size = new Vector3(4.5f, 1.44f, 1.8f);
    }

    // 기울인 둥근 판 하나 (z 축으로 angle 도)
    void Slab(Transform car, string name, Vector3 at, Vector3 size, float angle, Material m)
    {
        var go = BusBox(car, name, Vector3.zero, size, 0.02f, m);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0, 0, angle);
    }
}
