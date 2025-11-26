using UnityEngine;

public class BoostPickup : MonoBehaviour
{
    [Header("Boost Settings")]
    public float speedMultiplier = 1.3f;     // +30% скорости
    public float duration = 3f;              // длительность эффекта
    public float respawnTime = 5f;           // через сколько появится снова

    [Header("Visual Settings")]
    public GameObject visual;                // объект-модель бонуса
    public float rotationSpeed = 80f;

    [Header("Floating Animation")]
    public float floatAmplitude = 0.3f;      // высота подъема/опускания
    public float floatSpeed = 2f;            // скорость движения вверх-вниз

    [Header("Particle FX")]
    public ParticleSystem pickupEffect;      // эффект распадания

    private bool isTaken = false;
    private Vector3 startPos;

    void Start()
    {
        if (visual == null)
            visual = transform.GetChild(0).gameObject;

        startPos = transform.position;
    }

    void Update()
    {
        if (!isTaken)
        {
            AnimateRotation();
            AnimateFloating();
        }
    }

    void AnimateRotation()
    {
        transform.Rotate(0, rotationSpeed * Time.deltaTime, rotationSpeed * Time.deltaTime);
    }

    void AnimateFloating()
    {
        float offset = Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
        transform.position = new Vector3(startPos.x, startPos.y + offset, startPos.z);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isTaken) return;

        CarController car = other.GetComponentInParent<CarController>();
        if (car != null)
        {
            GiveBoost(car);
						car.coins += 1;
						car.coinsText.text = car.coins.ToString();
        }
    }

    void GiveBoost(CarController car)
    {
        isTaken = true;

        // запустить буст
        car.TryActivateBoost();

        // эффект распадания
        PlayPickupEffect();

        // скрыть визуал
        if (visual != null)
            visual.SetActive(false);

        // остановить парение и вернуть позицию
        transform.position = startPos;

        // респавн
        Invoke(nameof(Respawn), respawnTime);
    }

    void PlayPickupEffect()
    {
        if (pickupEffect == null) return;

        ParticleSystem fx = Instantiate(pickupEffect, transform.position, Quaternion.identity);
        
        // длительность системы частиц
        Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax);
    }


    void Respawn()
    {
        isTaken = false;

        if (visual != null)
            visual.SetActive(true);

        transform.position = startPos;
    }
}
