using UnityEngine;

public class MovingTrap : Trap
{
    private const float WaypointReachThresholdSqr = 0.25f * 0.25f;

    [SerializeField] private float speed;
    [SerializeField] private float speedRotation;
    [SerializeField] private Transform[] movingPoint;

    private int currentPointIndex;

    protected override void ResetTrapState()
    {
        base.ResetTrapState();

        if (!gameObject.activeSelf || !HasValidWaypoints())
        {
            return;
        }

        currentPointIndex = 0;
        transform.position = movingPoint[0].position;
        transform.localRotation = Quaternion.identity;
    }

    private void Update()
    {
        if (!HasValidWaypoints()) return;

        Transform targetPoint = movingPoint[currentPointIndex];
        if (targetPoint == null) return;

        Vector3 targetPos = targetPoint.position;
        transform.position = Vector3.MoveTowards(transform.position, targetPos, speed * Time.deltaTime);

        if ((transform.position - targetPos).sqrMagnitude < WaypointReachThresholdSqr)
        {
            currentPointIndex++;
            if (currentPointIndex >= movingPoint.Length)
            {
                currentPointIndex = 0;
            }
            targetPoint = movingPoint[currentPointIndex];
            if (targetPoint != null)
            {
                targetPos = targetPoint.position;
            }
        }

        float rotationStep = (transform.position.x > targetPos.x ? 1f : -1f) * speedRotation * Time.deltaTime;
        transform.Rotate(0f, 0f, rotationStep);
    }

    private bool HasValidWaypoints()
    {
        return movingPoint != null && movingPoint.Length > 0 && movingPoint[0] != null;
    }
}
