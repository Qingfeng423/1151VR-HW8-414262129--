using UnityEngine;

/// <summary>Moves a background sprite vertically at a fraction of camera motion.</summary>
public sealed class ParallaxBackground : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField, Range(0f, 1f)] private float parallaxFactor = 0.2f;
    private float startingY;
    private float startingTargetY;

    public void Configure(Transform cameraTarget, float factor)
    {
        target = cameraTarget;
        parallaxFactor = Mathf.Clamp01(factor);
    }

    private void Start()
    {
        if (target == null && Camera.main != null) target = Camera.main.transform;
        startingY = transform.position.y;
        startingTargetY = target != null ? target.position.y : startingY;
    }

    private void LateUpdate()
    {
        if (target == null) return;
        Vector3 position = transform.position;
        position.y = startingY + (target.position.y - startingTargetY) * parallaxFactor;
        transform.position = position;
    }
}
