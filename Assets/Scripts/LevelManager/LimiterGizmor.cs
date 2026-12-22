using UnityEngine;

public class LimiterGizmor : MonoBehaviour
{
    [SerializeField] private Transform start;
    [SerializeField] private Transform end;
    [SerializeField] private Transform groundLevel;

    public Transform StartPoint
    {
        get
        {
            if (start == null) start = transform.Find("StartPoint");
            return start;
        }
    }

    public Transform EndPoint
    {
        get
        {
            if (end == null) end = transform.Find("EndPoint");
            return end;
        }
    }

    public Transform GroundLevel => groundLevel;

    private void OnValidate()
    {
        if (start == null) start = transform.Find("StartPoint");
        if (end == null) end = transform.Find("EndPoint");
        if (groundLevel == null) groundLevel = transform.Find("Limiter");
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;

        if (start != null)
        {
            Gizmos.DrawLine(start.position, new Vector2(start.position.x, start.position.y + 1000f));
            Gizmos.DrawLine(start.position, new Vector2(start.position.x, start.position.y - 1000f));
        }

        if (end != null)
        {
            Gizmos.DrawLine(end.position, new Vector2(end.position.x, end.position.y + 1000f));
            Gizmos.DrawLine(end.position, new Vector2(end.position.x, end.position.y - 1000f));
        }

        if (groundLevel != null)
        {
            Gizmos.DrawLine(groundLevel.position, new Vector2(groundLevel.position.x + 1000f, groundLevel.position.y));
            Gizmos.DrawLine(groundLevel.position, new Vector2(groundLevel.position.x - 1000f, groundLevel.position.y));
        }
    }
}
