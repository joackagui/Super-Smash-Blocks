using UnityEngine;

// Spins the dizzy stars around a fighter's head.
public class FxSpin : MonoBehaviour
{
    public float speed = 300f;

    void Update()
    {
        transform.Rotate(0f, speed * Time.deltaTime, 0f, Space.World);
    }
}
