using UnityEngine;

public class PlacementByClick : MonoBehaviour
{
    [Header("Scatter Settings")]
    public GameObject prefab;            // что спавнить
    public LayerMask groundLayers;        // по чему можно ставить (земля)
    public LayerMask ignoreLayers;        // по чему НЕЛЬЗЯ ставить (дорога)
    public int amount = 20;               // сколько объектов за один клик
    public float radius = 5f;             // радиус кисти

    [Header("Randomization")]
    public bool randomRotation = true;
    public Vector2 scaleRange = new Vector2(0.9f, 1.2f);

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Scatter();
        }
    }

    void Scatter()
    {
        Camera cam = Camera.main;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);

        // точка центра кисти
        if (!Physics.Raycast(ray, out RaycastHit centerHit, 1000f, groundLayers))
            return;

        Vector3 center = centerHit.point;

        for (int i = 0; i < amount; i++)
        {
            // случайная точка внутри круга
            Vector2 rnd = Random.insideUnitCircle * radius;
            Vector3 offset = new Vector3(rnd.x, 20f, rnd.y);  // чуть выше для рейкаста

            Vector3 point = center + offset;

            // Raycast вниз
            if (Physics.Raycast(point, Vector3.down, out RaycastHit hit, 100f, groundLayers))
            {
                // ● ПРОВЕРКА: не дорога ли это
                if (((1 << hit.collider.gameObject.layer) & ignoreLayers) != 0)
                    continue;

                // Создание дерева
                GameObject obj = Instantiate(prefab, hit.point, Quaternion.identity);

                if (randomRotation)
                {
                    obj.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
                }

                float scale = Random.Range(scaleRange.x, scaleRange.y);
                obj.transform.localScale = Vector3.one * scale;
            }
        }
    }
}
