using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Полнофункциональный контроллер машины на WheelColliders:
/// - двигатель (motorTorque) и тормоза (brakeTorque)
/// - антиролл-бары, демпфирование угловой скорости
/// - простая traction control (пробуксовка)
/// - снижение управляемости на высокой скорости
/// - система буста (заряды, перезарядка, визуализация)
/// - API для бонусов (AddBoostCharge и TemporaryMultiplySpeed)
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
	[Header("Coin collecting")]
	public int coins = 0;
	public Text coinsText;

    [Header("Wheel Colliders")]
    public WheelCollider frontLeftWheel;
    public WheelCollider frontRightWheel;
    public WheelCollider rearLeftWheel;
    public WheelCollider rearRightWheel;

    [Header("Car Settings")]
    public float motorForce = 1500f;
    public float brakeForce = 2500f;
    public float maxSteerAngle = 30f;
    public float mass = 1300f;
		public float boostMultiplier = 1.0f;

    [Header("Stability Control")]
    public float antiRoll = 5000f;
    public float angularDamping = 2.0f;

    [Header("Traction / Slip")]
    [Tooltip("Порог скольжения (forward/sideways slip), выше которого срабатывает снижение тяги)")]
    public float slipThreshold = 0.6f;
    [Tooltip("Множитель мощности при сильной пробуксовке (0..1)")]
    public float tractionReductionFactor = 0.6f;
    [Tooltip("Скорость восстановления тяги (чем больше, тем быстрее восстанавливается)")]
    public float tractionRecoverSpeed = 1.5f;

    [Header("Steering at Speed")]
    [Tooltip("Скорость (m/s) с которой начинается падение управляемости")]
    public float speedSteerFalloffStart = 20f;
    [Tooltip("Скорость (m/s) к которой достигается минимальная управляемость")]
    public float speedSteerFalloffEnd = 60f;
    [Tooltip("Минимальная доля угла поворота")]
    public float minSteerMultiplier = 0.45f;

    [Header("Boost")]
    [Tooltip("Максимальное количество зарядов буста")]
    public int maxBoostUses = 30;
    [Tooltip("Множитель силы двигателя во время буста (например 1.3 -> +30%)")]
    public float boostForceMultiplier = 1.3f;
    [Tooltip("Длительность одного буста, сек")]
    public float boostDuration = 3f;
    [Tooltip("Время перезарядки одного заряда, сек")]
    public float boostCooldown = 5f;

    [Header("Visuals / FX")]
    [Tooltip("ParticleSystem для эффекта буста")]
    public ParticleSystem boostParticles;

    // ---- приватные поля ----
    private Rigidbody rb;
    private float horizontalInput;
    private float verticalInput;
    private bool isBraking;

    // traction state
    private float motorMultiplier = 1f;

    // boost state
    public int currentBoosts;
    public bool boostActive = false;
    public float boostTimer = 0f;
    private float boostCooldownTimer = 0f;

    // Для временных множителей (от бонуса), поддерживаем один активный Coroutine
    private Coroutine tempBoostCoroutine = null;

    // -------------------------
    // Unity callbacks
    // -------------------------
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = mass;

        // Центр масс чуть ниже для лучшей устойчивости:
        rb.centerOfMass = new Vector3(0f, -0.5f, 0f);

        SetupWheelFriction();
        SetupSuspension();

        boostCooldownTimer = 0f;

				coinsText.text = $"{coins}";
    }

    void Update()
    {
        // ввод
        horizontalInput = Input.GetAxis("Horizontal");
        verticalInput = Input.GetAxis("Vertical");
        isBraking = Input.GetKey(KeyCode.Space);

        // активация буста по Shift (левый или правый)
        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
        {
            TryActivateBoost();
        }

        // управление таймерами в Update — визуальная точность
        if (boostActive)
        {
            boostTimer -= Time.deltaTime;
            if (boostTimer <= 0f)
            {
                EndBoost();
            }
        }
    }

    void FixedUpdate()
    {
        HandleMotor();
        HandleSteering();
        ApplyAntiRollBars();
        DampAngularVelocity();
        UpdateWheels();

        RecoverTraction();
    }

    // -------------------------
    // Handling: motor / brakes
    // -------------------------
    void HandleMotor()
    {
        float appliedMultiplier = motorMultiplier * (boostActive ? boostForceMultiplier : 1f);
        float targetForce = verticalInput * motorForce * appliedMultiplier * boostMultiplier;

        // задний привод
        rearLeftWheel.motorTorque = targetForce;
        rearRightWheel.motorTorque = targetForce;

        // тормоз на всех колесах при удержании Space
        float brake = isBraking ? brakeForce : 0f;
        frontLeftWheel.brakeTorque = brake;
        frontRightWheel.brakeTorque = brake;
        rearLeftWheel.brakeTorque = brake;
        rearRightWheel.brakeTorque = brake;

        // применяем простую traction control
        ApplyTractionControl();
    }

    void HandleSteering()
    {
        // вычисляем снижение управляемости в зависимости от скорости
        float speed = rb.velocity.magnitude; // m/s
        float t = Mathf.InverseLerp(speedSteerFalloffStart, speedSteerFalloffEnd, speed);
        float steerMultiplier = Mathf.Lerp(1f, minSteerMultiplier, t);

        float angle = horizontalInput * maxSteerAngle * steerMultiplier;
        frontLeftWheel.steerAngle = angle;
        frontRightWheel.steerAngle = angle;
    }

    // -------------------------
    // Stability: anti-roll and damping
    // -------------------------
    void ApplyAntiRollBars()
    {
        ApplyAntiRoll(frontLeftWheel, frontRightWheel);
        ApplyAntiRoll(rearLeftWheel, rearRightWheel);
    }

    void ApplyAntiRoll(WheelCollider left, WheelCollider right)
    {
        WheelHit hitL, hitR;
        float travelL = 1f;
        float travelR = 1f;

        bool groundedL = left.GetGroundHit(out hitL);
        bool groundedR = right.GetGroundHit(out hitR);

        if (groundedL)
            travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance;
        if (groundedR)
            travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance;

        float antiRollForce = (travelL - travelR) * antiRoll;

        if (groundedL)
            rb.AddForceAtPosition(left.transform.up * -antiRollForce, left.transform.position);
        if (groundedR)
            rb.AddForceAtPosition(right.transform.up * antiRollForce, right.transform.position);
    }

    void DampAngularVelocity()
    {
        rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, Vector3.zero, Time.fixedDeltaTime * angularDamping);
    }

    // -------------------------
    // Traction control
    // -------------------------
    void ApplyTractionControl()
    {
        WheelHit hit;
        float maxSlip = 0f;

        if (rearLeftWheel.GetGroundHit(out hit)) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(hit.forwardSlip));
        if (rearRightWheel.GetGroundHit(out hit)) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(hit.forwardSlip));
        if (frontLeftWheel.GetGroundHit(out hit)) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(hit.sidewaysSlip));
        if (frontRightWheel.GetGroundHit(out hit)) maxSlip = Mathf.Max(maxSlip, Mathf.Abs(hit.sidewaysSlip));

        if (maxSlip > slipThreshold)
        {
            // уменьшить тягу плавно (не мгновенно)
            motorMultiplier = Mathf.Lerp(motorMultiplier, tractionReductionFactor, 0.25f);
        }
    }

    void RecoverTraction()
    {
        // восстанавливаем motorMultiplier к 1
        motorMultiplier = Mathf.Lerp(motorMultiplier, 1f, Time.fixedDeltaTime * tractionRecoverSpeed);
    }

    // -------------------------
    // Wheel setup and visuals
    // -------------------------
    void SetupWheelFriction()
    {
        WheelCollider[] wheels = { frontLeftWheel, frontRightWheel, rearLeftWheel, rearRightWheel };

        foreach (WheelCollider w in wheels)
        {
            if (w == null) continue;
            w.radius = 0.37f;

            // боковое трение
            WheelFrictionCurve side = w.sidewaysFriction;
            side.extremumSlip = 0.35f;
            side.extremumValue = 1.0f;
            side.asymptoteSlip = 0.55f;
            side.asymptoteValue = 0.8f;
            side.stiffness = 1.0f;
            w.sidewaysFriction = side;

            // продольное трение
            WheelFrictionCurve forward = w.forwardFriction;
            forward.extremumSlip = 0.4f;
            forward.extremumValue = 1.0f;
            forward.asymptoteSlip = 0.75f;
            forward.asymptoteValue = 0.6f;
            forward.stiffness = 1.0f;
            w.forwardFriction = forward;
        }
    }

    void SetupSuspension()
    {
        WheelCollider[] wheels = { frontLeftWheel, frontRightWheel, rearLeftWheel, rearRightWheel };

        foreach (WheelCollider w in wheels)
        {
            if (w == null) continue;
            JointSpring s = w.suspensionSpring;
            s.spring = 22000f;
            s.damper = 2500f;
            s.targetPosition = 0.5f;
            w.suspensionSpring = s;

            w.suspensionDistance = 0.28f;
        }
    }

    void UpdateWheels()
    {
        UpdateWheel(frontLeftWheel);
        UpdateWheel(frontRightWheel);
        UpdateWheel(rearLeftWheel);
        UpdateWheel(rearRightWheel);
    }

    void UpdateWheel(WheelCollider col)
    {
        if (col == null) return;
        if (col.transform.childCount == 0) return;

        Transform visual = col.transform.GetChild(0);
        col.GetWorldPose(out Vector3 pos, out Quaternion rot);
        visual.position = pos;
        visual.rotation = rot;
    }

    // -------------------------
    // Boost system
    // -------------------------
    public void TryActivateBoost()
    {
				currentBoosts ++;
        if (boostActive || currentBoosts <= 0) 
				{
					return;
				}

        ActivateBoost();
    }

    void ActivateBoost()
    {
        boostActive = true;
        boostTimer = boostDuration;
        currentBoosts = Mathf.Max(0, currentBoosts - 1);
				Debug.Log("BoostisActive");

        // Запуск перезарядки для восстановления следующего заряда
        if (currentBoosts < maxBoostUses)
            boostCooldownTimer = boostCooldown;

        if (boostParticles) {
					ParticleSystem fx = Instantiate(boostParticles, transform.position, Quaternion.identity);
        
        // длительность системы частиц
        Destroy(fx.gameObject, fx.main.duration + fx.main.startLifetime.constantMax);
				}
    }

    void EndBoost()
    {
        boostActive = false;
        boostTimer = 0f;
    }

    // -------------------------
    // Public getters (для UI)
    // -------------------------
    public float GetSpeedKmh()
    {
        return rb.velocity.magnitude * 3.6f;
    }

    public int GetCurrentBoosts()
    {
        return currentBoosts;
    }

    public float GetBoostCooldownTimer()
    {
        return Mathf.Max(0f, boostCooldownTimer);
    }

    public float GetBoostCooldownNormalized()
    {
        if (boostCooldown <= 0.0001f) return 0f;
        return Mathf.Clamp01(boostCooldownTimer / boostCooldown);
    }

    public bool IsBoostActive()
    {
        return boostActive;
    }

    public float GetMaxBoostCooldown()
    {
        return boostCooldown;
    }
}
