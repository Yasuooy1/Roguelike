using UnityEngine;

/// <summary>
/// Procedural 2D snowfall particle effect for Map 2.
/// Attach to an empty GameObject in the scene; it automatically configures
/// a ParticleSystem and follows the main camera so snow covers the viewport.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class SnowfallEffect : MonoBehaviour
{
    [Header("Follow Camera")]
    [Tooltip("Keep the snow emitter centered on the target camera (defaults to Camera.main if empty).")]
    [SerializeField] private bool followTarget = true;
    [SerializeField] private Transform targetCamera;
    [SerializeField] private float cameraOffsetY = 0f;

    [Header("Snowflake Settings")]
    [SerializeField] private float emissionRate = 35f;
    [SerializeField] private int maxParticles = 180;
    [SerializeField] private float spawnWidth = 28f;
    [SerializeField] private float spawnHeight = 16f;
    [SerializeField] private float fallSpeedMin = 1.5f;
    [SerializeField] private float fallSpeedMax = 3.2f;
    [SerializeField] private float flakeSizeMin = 0.08f;
    [SerializeField] private float flakeSizeMax = 0.22f;
    [SerializeField] private float lifetime = 8f;
    [SerializeField] private Color snowColor = new Color(0.92f, 0.96f, 1f, 0.85f);

    [Header("Wind & Sway")]
    [SerializeField] private float windX = -0.4f;
    [SerializeField] private float swayStrength = 0.6f;
    [SerializeField] private float swayFrequency = 0.5f;

    [Header("Rendering")]
    [SerializeField] private int sortingOrder = 50;
    [SerializeField] private Material customMaterial;

    private ParticleSystem _ps;
    private Texture2D _generatedTexture;

    private void Awake()
    {
        _ps = GetComponent<ParticleSystem>();
        if (targetCamera == null && Camera.main != null)
        {
            targetCamera = Camera.main.transform;
        }
        ConfigureParticleSystem();
        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (!followTarget) return;

        if (targetCamera == null && Camera.main != null)
        {
            targetCamera = Camera.main.transform;
        }

        SnapToTarget();
    }

    private void SnapToTarget()
    {
        if (targetCamera != null)
        {
            Vector3 camPos = targetCamera.position;
            transform.position = new Vector3(camPos.x, camPos.y + cameraOffsetY, 0f);
        }
    }

    private void OnDestroy()
    {
        if (_generatedTexture != null)
        {
            Destroy(_generatedTexture);
        }
    }

    private void ConfigureParticleSystem()
    {
        // Main module
        var main = _ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(fallSpeedMin, fallSpeedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(flakeSizeMin, flakeSizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = snowColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.gravityModifier = 0f;

        // Emission module
        var emission = _ps.emission;
        emission.enabled = true;
        emission.rateOverTime = emissionRate;

        // Shape module (full-screen 2D area centered on the camera)
        var shape = _ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(spawnWidth, spawnHeight, 1f);
        shape.rotation = new Vector3(0f, 0f, 180f); // Emit downward

        // Velocity over lifetime (slight wind)
        var velocity = _ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = windX;
        velocity.y = 0f;
        velocity.z = 0f;

        // Noise module (organic swaying)
        var noise = _ps.noise;
        noise.enabled = true;
        noise.strength = swayStrength;
        noise.frequency = swayFrequency;
        noise.scrollSpeed = 0.25f;
        noise.damping = true;
        noise.octaveCount = 1;

        // Color over lifetime (smooth fade in & fade out)
        var colorOverLifetime = _ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.1f),
                new GradientAlphaKey(1f, 0.8f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = grad;

        // Renderer module
        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = sortingOrder;

        if (customMaterial != null)
        {
            renderer.material = customMaterial;
        }
        else
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                Material mat = new Material(shader);
                _generatedTexture = CreateSnowflakeTexture(32);
                mat.mainTexture = _generatedTexture;
                renderer.material = mat;
            }
        }

        if (!_ps.isPlaying)
        {
            _ps.Play();
        }
    }

    /// <summary>
    /// Generates a soft, radial-glowing snowflake texture at runtime.
    /// </summary>
    private static Texture2D CreateSnowflakeTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float radius = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                float alpha = Mathf.Clamp01(1f - dist);
                // Smoothstep falloff for soft snowflake look
                alpha = alpha * alpha * (3f - 2f * alpha);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return tex;
    }
}
