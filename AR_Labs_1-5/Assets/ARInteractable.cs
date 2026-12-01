using System.Collections.Generic;
using UnityEngine;

public class ARInteractable : MonoBehaviour
{
    [Header("Зміна текстури")]
    [SerializeField] private Texture2D[] textures;
    [SerializeField] private Color[] fallbackColors =
    {
        new Color(0.33f, 0.42f, 0.18f),
        new Color(0.76f, 0.64f, 0.45f),
        new Color(0.85f, 0.87f, 0.90f),
        new Color(0.30f, 0.32f, 0.35f)
    };

    [Header("Колайдер")]
    [SerializeField] private float colliderPadding = 0.03f;

    [Header("Розпізнавання тапів")]
    [SerializeField] private float multiTapWindow = 0.35f;

    [Header("Анімація")]
    [SerializeField] private Animator animator;
    [SerializeField] private string animatorBoolName = "IsAnimating";
    [SerializeField] private float spinSpeed = 45f;
    [SerializeField] private float pulseAmplitude = 0.08f;
    [SerializeField] private float pulseFrequency = 1.5f;

    public Vector3 OriginalScale { get; private set; }
    public bool IsAnimating { get; private set; }

    public Vector3 BaseScale
    {
        get => baseScale;
        set
        {
            baseScale = value;
            if (!IsAnimating || animator != null) transform.localScale = value;
        }
    }

    private Vector3 baseScale;
    private int tapCount;
    private float lastTapTime;
    private float animationTime;
    private int styleIndex;

    private readonly List<Material> materials = new List<Material>();
    private readonly List<Texture> originalTextures = new List<Texture>();
    private readonly List<Color> originalColors = new List<Color>();

    private void Awake()
    {

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            foreach (Material m in r.materials)
            {
                materials.Add(m);
                originalTextures.Add(m.mainTexture);
                originalColors.Add(m.color);
            }
        }

        if (GetComponentInChildren<Collider>() == null) AddFittedBoxCollider();
    }

    // Start, not Awake: the spawner sets the item scale right after Instantiate.
    private void Start()
    {
        OriginalScale = transform.localScale;
        baseScale = OriginalScale;
    }

    public void RegisterTap()
    {
        tapCount++;
        lastTapTime = Time.time;
    }

    private void Update()
    {
        if (tapCount > 0 && Time.time - lastTapTime > multiTapWindow)
        {
            int count = tapCount;
            tapCount = 0;

            if (count == 2) NextStyle();
            else if (count >= 3) ToggleAnimation();
        }

        if (IsAnimating && animator == null) AnimateByCode();
    }

    private void NextStyle()
    {
        int styleCount = textures != null && textures.Length > 0 ? textures.Length : fallbackColors.Length;
        styleIndex = (styleIndex + 1) % (styleCount + 1);

        for (int i = 0; i < materials.Count; i++)
        {
            Material m = materials[i];

            if (styleIndex == 0)
            {
                m.mainTexture = originalTextures[i];
                m.color = originalColors[i];
            }
            else if (textures != null && textures.Length > 0)
            {
                m.mainTexture = textures[styleIndex - 1];
                m.color = Color.white;
            }
            else
            {
                m.color = fallbackColors[styleIndex - 1];
            }
        }
    }

    private void ToggleAnimation()
    {
        IsAnimating = !IsAnimating;
        animationTime = 0f;

        if (animator != null)
        {
            animator.SetBool(animatorBoolName, IsAnimating);
        }
        else if (!IsAnimating)
        {
            transform.localScale = baseScale;
        }
    }

    private void AnimateByCode()
    {
        animationTime += Time.deltaTime;

        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        float pulse = 1f + Mathf.Sin(animationTime * pulseFrequency * 2f * Mathf.PI) * pulseAmplitude;
        transform.localScale = baseScale * pulse;
    }

    private void AddFittedBoxCollider()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            gameObject.AddComponent<BoxCollider>();
            return;
        }

        Quaternion savedRotation = transform.rotation;
        transform.rotation = Quaternion.identity;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        bounds.Expand(colliderPadding * 2f);

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Vector3 lossy = transform.lossyScale;
        box.center = transform.InverseTransformPoint(bounds.center);
        box.size = new Vector3(bounds.size.x / lossy.x, bounds.size.y / lossy.y, bounds.size.z / lossy.z);

        transform.rotation = savedRotation;
    }
}
