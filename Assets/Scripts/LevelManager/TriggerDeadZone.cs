using UnityEngine;

public class TriggerDeadZone : MonoBehaviour
{
    [SerializeField] private Transform targetToFollow;

    private void Awake()
    {
        if (targetToFollow == null && Camera.main != null)
        {
            targetToFollow = Camera.main.transform;
        }
    }

    private void LateUpdate()
    {
        if (targetToFollow != null)
        {
            // Bám theo trục X của Camera nhưng giữ cố định độ cao Y dưới đáy vực
            transform.position = new Vector3(targetToFollow.position.x, transform.position.y, transform.position.z);
        }
    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out Player _))
        {
            GameManager.instance.RestartLevel();
        }
    }
}
