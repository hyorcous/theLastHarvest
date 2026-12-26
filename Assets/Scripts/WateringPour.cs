using UnityEngine;

// Sulama: su, kabın süzgecinden sulanan toprağa gerçekten dökülür. Kabın eldeki duruşuna dokunmaz.
public class WateringPour : MonoBehaviour
{
    // Sulama kabı modelinde süzgecin yeri (modelin kendi ölçüsünde)
    private static readonly Vector3 SpoutLocal = new Vector3(0f, 8.2f, 66f);

    // Animasyonun kabın toprağa eğildiği bölümü (0-1)
    private const float PourStart = 0.36f;
    private const float PourEnd = 0.62f;

    private const float DropsPerSecond = 90f;
    private const float FlightTime = 0.38f;
    private const float Spread = 0.24f;

    private PlayerToolController controller;
    private ParticleSystem drops;
    private float pending;

    public static void Attach(GameObject can)
    {
        if (can != null && !can.TryGetComponent(out WateringPour _)) can.AddComponent<WateringPour>();
    }

    void LateUpdate()
    {
        if (controller == null) controller = PlayerToolController.Instance != null ? PlayerToolController.Instance : FindAnyObjectByType<PlayerToolController>();
        if (controller == null || !controller.TryGetWatering(out Vector3 target, out float progress) ||
            progress < PourStart || progress > PourEnd)
        {
            pending = 0f;
            return;
        }

        if (drops == null) drops = CreateDrops();
        if (drops == null) return;

        Vector3 from = transform.TransformPoint(SpoutLocal);
        pending += DropsPerSecond * Time.deltaTime;
        while (pending >= 1f)
        {
            pending -= 1f;
            Vector2 offset = Random.insideUnitCircle * Spread;
            Vector3 to = target + new Vector3(offset.x, 0.05f, offset.y);
            Vector3 velocity = (to - from) / FlightTime - 0.5f * FlightTime * Physics.gravity;

            // Aynı karede çıkan damlalar üst üste binmesin: her biri akışın biraz ilerisinden başlar
            float age = Random.value * Mathf.Min(Time.deltaTime, 0.1f);
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
            {
                position = from + Random.insideUnitSphere * 0.02f + velocity * age + 0.5f * age * age * Physics.gravity,
                velocity = velocity + Physics.gravity * age,
                startLifetime = FlightTime - age
            };
            drops.Emit(p, 1);
        }
    }

    void OnDestroy()
    {
        if (drops != null) Destroy(drops.gameObject);
    }

    static ParticleSystem CreateDrops()
    {
        Material material = Resources.Load<Material>("Environment/M_WaterDrop");
        if (material == null) return null;

        GameObject go = new GameObject("WateringDrops (Runtime)");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.011f, 0.019f);
        main.startColor = new Color(0.55f, 0.80f, 0.95f, 0.9f);
        main.maxParticles = 200;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 2.5f;
        renderer.velocityScale = 0.02f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }
}
