using UnityEngine;

public class MoveMarker : MonoBehaviour
{
    [SerializeField] private ParticleSystem particles;

    public float Duration => particles.main.duration;

    public void Play(Vector3 pos, Vector3 normal)
    {
        transform.position = pos + normal * 0.02f;
        particles.Clear();
        particles.Play();
    }
}