using UnityEngine;

public class PickupSpawner : MonoBehaviour
{
    [SerializeField] private GameObject prefab;
    public int objectCount;
    public Vector3 origin = Vector3.zero;
    public float radius = 1f;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Vector3[] coordinates = GetCirclePoints(objectCount, origin, radius);
        for (int i = 0; i < objectCount; ++i)
        {
            Instantiate(prefab, coordinates[i], Quaternion.identity);       
        }
    }

    public Vector3[] GetCirclePoints(int n, Vector3 origin, float r)
    {
        var points = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            points[i] = origin + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }
        return points;
    }
}
