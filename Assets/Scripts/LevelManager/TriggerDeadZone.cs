using UnityEngine;

[DefaultExecutionOrder(1000)]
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
            // Bám theo trục X của Camera ngay sau nhịp cập nhật của CinemachineBrain
            transform.position = new Vector3(targetToFollow.position.x, transform.position.y, transform.position.z);
        }
    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        Player player = collision.GetComponent<Player>() ?? collision.GetComponentInParent<Player>();
        if (player == null && !collision.CompareTag("Player")) return;

        if (player != null)
        {
            player.ForceStopForGameOver();
        }

        if (GameManager.instance != null)
        {
            GameManager.instance.HandlePlayerDeath();
        }
    }
}
