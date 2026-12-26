using UnityEngine;

/// <summary>Copies only the target's vertical position to the camera.</summary>
public sealed class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    private float fixedX;
    private float fixedZ;

    private void Awake()
    {
        fixedX = transform.position.x;
        fixedZ = transform.position.z;
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }
        if (target != null)
            transform.position = new Vector3(fixedX, target.position.y, fixedZ);
    }

    private void LateUpdate()
    {
        if (target == null) return;
        transform.position = new Vector3(fixedX, target.position.y, fixedZ);
    }
}
