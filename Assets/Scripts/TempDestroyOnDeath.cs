using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class TempDestroyOnDeath : MonoBehaviour
{
    [SerializeField] private Unit unit;
    [SerializeField] private float despawnTime = 2.5f;

    void OnEnable()
    {
        unit.OnUnitDies += HandleDestroyObstacle;
    }
    private void OnDisable()
    {
        unit.OnUnitDies -= HandleDestroyObstacle;
    }
    void HandleDestroyObstacle()
    {
        StartCoroutine(PlayDeath());
    }
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP/HDRP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    private IEnumerator PlayDeath()
    {
        var meshRenderer = unit.GetComponent<MeshRenderer>();
        var boxCollider = unit.GetComponent<BoxCollider>();
        var obstacle = unit.GetComponent<NavMeshObstacle>();

        boxCollider.enabled = false; // no hits or blocking while dying
        obstacle.enabled = false;   // set back to true in the reset block

        Material material = meshRenderer.sharedMaterial;
        int colorId = material.HasProperty(BaseColorId) ? BaseColorId : ColorId;
        Color color = material.GetColor(colorId);
        float startAlpha = color.a;
        var block = new MaterialPropertyBlock();

        for (float t = 0f; t < despawnTime; t += Time.deltaTime)
        {
            color.a = Mathf.Lerp(startAlpha, 0f, t / despawnTime);
            block.SetColor(colorId, color);
            meshRenderer.SetPropertyBlock(block);
            yield return null;
        }

        unit.gameObject.SetActive(false);

        // Reset so a pooled or reused unit comes back visible and collidable
        meshRenderer.SetPropertyBlock(null);
        boxCollider.enabled = true;
        obstacle.enabled = true;
    }
}
