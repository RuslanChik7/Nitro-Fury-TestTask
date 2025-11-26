using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;             // Машина, за которой следим
    public Rigidbody targetRb;           // Rigidbody машины (для FOV во время буста)

    [Header("Position Settings")]
    public Vector3 offset = new Vector3(0, 4.5f, -7f);  // Смещение камеры
    public float followSpeed = 5f;                      // Плавность слежения

    [Header("Rotation Settings")]
    public float rotationSpeed = 6f;                    // Плавность поворота
    public float tiltAmount = 2f;                       // Наклон при повороте (влево/вправо)

    [Header("FOV Boost Effect")]
    public Camera cam;
    public float normalFOV = 60f;
    public float boostFOV = 75f;
    public float fovLerpSpeed = 4f;

    private CarController car;

    void Start()
    {
        if (cam == null)
            cam = GetComponent<Camera>();

        if (target != null)
            car = target.GetComponent<CarController>();
    }

    void FixedUpdate()
    {
        if (target == null) return;

        FollowTarget();
        RotateToTarget();
        UpdateFOV();
    }

    // ---------------------------
    //  CAMERA POSITION
    // ---------------------------
    void FollowTarget()
    {
        Vector3 desiredPos = target.TransformPoint(offset);
        transform.position = Vector3.Lerp(
            transform.position,
            desiredPos,
            Time.fixedDeltaTime * followSpeed
        );
    }

    // ---------------------------
    //  CAMERA ROTATION
    // ---------------------------
    void RotateToTarget()
    {
        // направление вперёд машины
        Vector3 forwardDir = target.forward;

        // наклон камеры при повороте
        float tilt = -Input.GetAxis("Horizontal") * tiltAmount;

        Quaternion desiredRot = Quaternion.LookRotation(forwardDir, Vector3.up)
                               * Quaternion.Euler(0, 0, tilt);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            desiredRot,
            Time.fixedDeltaTime * rotationSpeed
        );
    }

    // ---------------------------
    //  FOV BOOST EFFECT
    // ---------------------------
    void UpdateFOV()
    {
        if (car == null) return;

        float targetFOV = car.boostActive ? boostFOV : normalFOV;

        cam.fieldOfView = Mathf.Lerp(
            cam.fieldOfView,
            targetFOV,
            Time.deltaTime * fovLerpSpeed
        );
    }
}
