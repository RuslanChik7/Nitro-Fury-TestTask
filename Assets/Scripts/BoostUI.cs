using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BoostUI : MonoBehaviour
{
    [Header("References")]
    public CarController car;
    public Rigidbody carRb;

    [Header("UI Elements")]
    public Text speedText;
    public Slider boostBar;
    public Text boostCountText; // если используем заряды

    void Update()
    {
        if (car == null || carRb == null) return;

        UpdateSpeed();
        UpdateBoost();
    }

    // -----------------------------
    // SPEED
    // -----------------------------
    void UpdateSpeed()
    {
        float speedKmh = carRb.velocity.magnitude * 3.6f;
        speedText.text = Mathf.RoundToInt(speedKmh).ToString() + " км/ч";
    }

    // -----------------------------
    // BOOST
    // -----------------------------
    void UpdateBoost()
    {
        //
        // 1) Полоса показывает длительность текущего буста
        //
        if (boostBar != null)
        {
            if (car.boostActive)
            {
                boostBar.value = car.boostTimer / car.boostDuration;
            }
            else
            {
                boostBar.value = 0f;
            }
        }

        //
        // 2) Количество зарядов (если нужно)
        //
        if (boostCountText != null)
        {
            boostCountText.text = "Кол-во ускорений: " + car.currentBoosts.ToString();
        }
    }
}
