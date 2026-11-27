using UnityEngine;

public class CoinPickup : MonoBehaviour
{
    public PhotoLevelController levelController;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            levelController.CoinCollected();

            Destroy(gameObject);
        }
    }
}

