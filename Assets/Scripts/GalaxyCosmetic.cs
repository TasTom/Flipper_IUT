using UnityEngine;

/// <summary>
/// Animation purement décorative de la table Galaxie : la planète tourne, ses lunes orbitent et
/// les étoiles scintillent. Aucun collider, aucun effet sur la physique ni sur le score.
/// </summary>
[DisallowMultipleComponent]
public class GalaxyCosmetic : MonoBehaviour
{
    [Header("Planète et orbites")]
    [SerializeField] private Transform planet;
    [SerializeField] private Transform moonOrbit;
    [SerializeField] private Transform[] twinklers;

    [Header("Vitesses")]
    [SerializeField] private float planetSpin = 8f;
    [SerializeField] private float moonOrbitSpeed = 26f;
    [SerializeField] private float twinkleSpeed = 2.4f;
    [SerializeField] private float twinkleAmount = 0.22f;

    private Vector3[] baseScales = System.Array.Empty<Vector3>();
    private float phase;

    private void Awake()
    {
        if (twinklers == null)
        {
            baseScales = System.Array.Empty<Vector3>();
            return;
        }

        baseScales = new Vector3[twinklers.Length];
        for (int i = 0; i < twinklers.Length; i++)
        {
            baseScales[i] = twinklers[i] != null ? twinklers[i].localScale : Vector3.one;
        }

        phase = (transform.position.x * 0.73f + transform.position.z * 1.17f) % (Mathf.PI * 2f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        if (planet != null)
        {
            planet.Rotate(Vector3.up, planetSpin * dt, Space.Self);
        }

        if (moonOrbit != null)
        {
            moonOrbit.Rotate(Vector3.up, moonOrbitSpeed * dt, Space.Self);
        }

        if (twinklers == null || baseScales.Length != twinklers.Length)
        {
            return;
        }

        float t = Time.time * twinkleSpeed + phase;
        for (int i = 0; i < twinklers.Length; i++)
        {
            if (twinklers[i] == null)
            {
                continue;
            }

            float pulse = 1f + Mathf.Sin(t + i * 1.37f) * Mathf.Clamp01(twinkleAmount);
            twinklers[i].localScale = baseScales[i] * pulse;
        }
    }
}
