using System;
using System.Text;
using UnityEngine;

/// <summary>Repositions the existing cloud platforms into a reachable random route whenever GameScene loads.</summary>
public sealed class CloudTowerLayout : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private Transform platformRoot;
    [SerializeField] private Transform startPlatform;
    [SerializeField] private Transform summitPlatform;
    [SerializeField] private int platformCount = 12;
    [SerializeField] private float firstStepY = -4.3f;
    [SerializeField] private float stepRise = 1.68f;
    [SerializeField] private float verticalJitter = .12f;
    [SerializeField] private float minRouteX = -4.2f;
    [SerializeField] private float maxRouteX = 4.2f;
    [SerializeField, Range(.5f, .9f)] private float reachSafety = .68f;
    [SerializeField, Min(0f)] private float minHorizontalStagger = 1.1f;
    [SerializeField, Min(0f)] private float minVisibleGap = .25f;
    [SerializeField, Range(1, 200)] private int layoutAttempts = 100;

    private void Start()
    {
        GenerateLayout();
    }

    /// <summary>Called by the scene builder before saving so all object references are serialized.</summary>
    public void Configure(PlayerController playerController, Transform platforms, Transform start, Transform summit,
        int count, float firstY, float rise)
    {
        player = playerController;
        platformRoot = platforms;
        startPlatform = start;
        summitPlatform = summit;
        platformCount = count;
        firstStepY = firstY;
        stepRise = rise;
    }

    private void GenerateLayout()
    {
        if (player == null || platformRoot == null || startPlatform == null || summitPlatform == null)
        {
            Debug.LogError("CloudTowerLayout is missing its player or route references.", this);
            return;
        }

        Transform[] steps = new Transform[platformCount];
        BoxCollider2D[] colliders = new BoxCollider2D[platformCount];
        for (int i = 0; i < platformCount; i++)
        {
            Transform step = platformRoot.Find("Cloud Tower Step " + (i + 1));
            if (step == null || !step.TryGetComponent(out BoxCollider2D box))
            {
                Debug.LogError("CloudTowerLayout is missing a generated step or BoxCollider2D.", this);
                return;
            }
            steps[i] = step;
            colliders[i] = box;
        }

        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body == null || body.mass <= 0f)
        {
            Debug.LogError("CloudTowerLayout requires a player Rigidbody2D with positive mass.", this);
            return;
        }

        int seed = Environment.TickCount ^ Guid.NewGuid().GetHashCode();
        System.Random random = new System.Random(seed);
        float gravity = Mathf.Abs(Physics2D.gravity.y) * body.gravityScale;
        if (gravity <= .01f)
        {
            Debug.LogError("CloudTowerLayout cannot estimate jump reach with zero gravity.", this);
            return;
        }

        // Keep the summit fixed while lightly varying each step's height. This
        // makes the route look different each run without creating steep gaps.
        float[] ys = new float[platformCount];
        for (int i = 0; i < platformCount; i++)
            ys[i] = firstStepY + i * stepRise + ((float)random.NextDouble() * 2f - 1f) * verticalJitter;

        CircleCollider2D playerCircle = player.GetComponent<CircleCollider2D>();
        if (playerCircle == null)
        {
            Debug.LogError("CloudTowerLayout requires the player's CircleCollider2D.", this);
            return;
        }
        float playerRadius = playerCircle.bounds.extents.x;

        float[] jumpReach = new float[platformCount + 1];
        float previousTop = startPlatform.GetComponent<BoxCollider2D>().bounds.max.y;
        float previousWidth = startPlatform.GetComponent<BoxCollider2D>().bounds.size.x;
        for (int i = 0; i <= platformCount; i++)
        {
            BoxCollider2D nextCollider = i == platformCount
                ? summitPlatform.GetComponent<BoxCollider2D>()
                : colliders[i];
            if (nextCollider == null)
            {
                Debug.LogError("CloudTowerLayout route endpoint needs a BoxCollider2D.", this);
                return;
            }

            float centerY = i == platformCount ? summitPlatform.position.y : ys[i];
            float topY = centerY + nextCollider.size.y * Mathf.Abs(nextCollider.transform.lossyScale.y) * .5f;
            float rise = topY - previousTop;
            float initialVelocity = player.JumpImpulse / body.mass;
            float discriminant = initialVelocity * initialVelocity - 2f * gravity * rise;
            if (discriminant <= 0f)
            {
                Debug.LogError($"CloudTowerLayout generated an unreachable vertical gap ({rise:F2}).", this);
                return;
            }

            float airtime = (initialVelocity + Mathf.Sqrt(discriminant)) / gravity;
            float physicalReach = player.MoveSpeed * airtime;
            float landingWidth = (previousWidth + nextCollider.bounds.size.x) * .5f;
            // Keep the full player radius plus an extra margin inside the
            // landing surfaces; this is stricter than center-to-center reach.
            jumpReach[i] = Mathf.Min(physicalReach * reachSafety,
                landingWidth - playerRadius - .2f);
            previousTop = topY;
            previousWidth = nextCollider.bounds.size.x;
        }

        float[] remainingReach = new float[platformCount + 1];
        for (int i = platformCount - 1; i >= 0; i--)
            remainingReach[i] = remainingReach[i + 1] + jumpReach[i + 1];

        float[] chosenX = new float[platformCount];
        bool routeFound = false;
        for (int attempt = 0; attempt < layoutAttempts && !routeFound; attempt++)
        {
            float lastX = startPlatform.position.x;
            bool candidateValid = true;
            for (int i = 0; i < platformCount; i++)
            {
                float reachFromPrevious = jumpReach[i];
                float goalBudget = remainingReach[i];
                float low = Mathf.Max(minRouteX, lastX - reachFromPrevious,
                    summitPlatform.position.x - goalBudget);
                float high = Mathf.Min(maxRouteX, lastX + reachFromPrevious,
                    summitPlatform.position.x + goalBudget);

                // Require a readable left/right stagger while staying inside
                // the reachable interval. Sample from either legal side.
                float leftHigh = Mathf.Min(high, lastX - minHorizontalStagger);
                float rightLow = Mathf.Max(low, lastX + minHorizontalStagger);
                float leftLength = Mathf.Max(0f, leftHigh - low);
                float rightLength = Mathf.Max(0f, high - rightLow);
                float totalLength = leftLength + rightLength;
                if (totalLength < .001f)
                {
                    candidateValid = false;
                    break;
                }

                float pick = (float)random.NextDouble() * totalLength;
                float x = pick < leftLength
                    ? low + pick
                    : rightLow + (pick - leftLength);
                chosenX[i] = x;
                lastX = x;
            }

            if (!candidateValid)
                continue;

            for (int i = 0; i < platformCount; i++)
                steps[i].position = new Vector3(chosenX[i], ys[i], steps[i].position.z);

            // Check actual SpriteRenderer world bounds after transforms move.
            // A pair is clear if its horizontal OR vertical visible bounds
            // have at least the configured open gap.
            Transform previous = startPlatform;
            bool spacingValid = HasVisibleGap(previous, steps[0]);
            for (int i = 1; i < platformCount && spacingValid; i++)
                spacingValid = HasVisibleGap(steps[i - 1], steps[i]);
            if (spacingValid)
                spacingValid = HasVisibleGap(steps[platformCount - 1], summitPlatform);
            routeFound = spacingValid;
        }

        if (!routeFound)
        {
            Debug.LogError("CloudTowerLayout could not generate a reachable route with the requested visible spacing. Existing positions were retained.", this);
            return;
        }

        StringBuilder layout = new StringBuilder();
        for (int i = 0; i < platformCount; i++)
        {
            if (i > 0) layout.Append("; ");
            layout.AppendFormat("{0:F2},{1:F2}", steps[i].position.x, steps[i].position.y);
        }
        Debug.Log($"CLOUD_LAYOUT seed={seed}: {layout}", this);
    }

    private bool HasVisibleGap(Transform a, Transform b)
    {
        Renderer visualA = a.GetComponentInChildren<SpriteRenderer>();
        Renderer visualB = b.GetComponentInChildren<SpriteRenderer>();
        if (visualA == null || visualB == null)
        {
            Debug.LogError($"Cloud layout spacing check needs SpriteRenderers on {a.name} and {b.name}.", this);
            return false;
        }

        Bounds boundsA = visualA.bounds;
        Bounds boundsB = visualB.bounds;
        float xGap = Mathf.Abs(boundsA.center.x - boundsB.center.x) - (boundsA.extents.x + boundsB.extents.x);
        float yGap = Mathf.Abs(boundsA.center.y - boundsB.center.y) - (boundsA.extents.y + boundsB.extents.y);
        return xGap >= minVisibleGap || yGap >= minVisibleGap;
    }
}
