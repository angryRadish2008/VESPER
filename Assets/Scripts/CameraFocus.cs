using System.Reflection;
using UnityEngine;

// Плавно переводить камеру з Каїна на іншу точку (розмова з Наставником, бій) і повертає назад.
// Працює з Cinemachine: на час сценки підміняє ціль Follow у віртуальній камері (CinemachineCamera)
// на невидиму точку фокусу. Якщо Cinemachine немає — рухає звичайну камеру сам.
public class CameraFocus : MonoBehaviour
{
    [Tooltip("Віртуальна камера Cinemachine (компонент CinemachineCamera). Порожньо — знайдеться сама")]
    public Behaviour cinemachineCamera;
    [Tooltip("За скільки секунд точка фокусу приблизно доїжджає до цілі")]
    public float smoothTime = 0.7f;
    [Tooltip("Як швидко змінюється наближення камери")]
    public float zoomSpeed = 1.5f;

    public bool IsActive { get; private set; }

    private Transform focusPoint;
    private Vector3 targetPosition;
    private Vector3 velocity;
    private Transform originalFollow;
    private PropertyInfo followProperty;
    private FieldInfo lensField;
    private FieldInfo orthoField;
    private float originalOrtho = -1f;
    private float targetOrtho = -1f;

    private Camera directCamera;
    private Behaviour disabledBrain;

    // Почати: точка фокусу з'являється там, де зараз камера дивиться (на гравця)
    public void Begin(Vector2 startPoint)
    {
        if (IsActive) return;
        IsActive = true;

        if (focusPoint == null)
        {
            focusPoint = new GameObject("CameraFocusPoint").transform;
            focusPoint.SetParent(transform, false);
        }
        focusPoint.position = new Vector3(startPoint.x, startPoint.y, 0f);
        targetPosition = focusPoint.position;
        velocity = Vector3.zero;

        if (cinemachineCamera == null) cinemachineCamera = FindCinemachineCamera();
        if (cinemachineCamera != null && TrySetupCinemachine()) return;

        // Запасний варіант: камеру рухаємо самі
        directCamera = Camera.main;
        if (directCamera != null)
        {
            foreach (Behaviour b in directCamera.GetComponents<Behaviour>())
            {
                if (b != null && b.enabled && b.GetType().Name == "CinemachineBrain")
                {
                    b.enabled = false;
                    disabledBrain = b;
                }
            }
            originalOrtho = directCamera.orthographicSize;
            targetOrtho = originalOrtho;
        }
    }

    public void SetTarget(Vector2 point)
    {
        targetPosition = new Vector3(point.x, point.y, 0f);
    }

    // Наближення: розмір ортографічної камери. 0 або менше — як було на початку
    public void SetZoom(float orthographicSize)
    {
        targetOrtho = orthographicSize > 0f ? orthographicSize : originalOrtho;
    }

    // Повернути камеру до гравця
    public void End()
    {
        if (!IsActive) return;
        IsActive = false;

        if (cinemachineCamera != null && followProperty != null)
        {
            followProperty.SetValue(cinemachineCamera, originalFollow);
            if (originalOrtho > 0f) SetCinemachineOrtho(originalOrtho);
        }
        if (disabledBrain != null) disabledBrain.enabled = true;
        if (directCamera != null && originalOrtho > 0f) directCamera.orthographicSize = originalOrtho;
        disabledBrain = null;
        directCamera = null;
    }

    private void LateUpdate()
    {
        if (!IsActive || focusPoint == null) return;

        focusPoint.position = Vector3.SmoothDamp(focusPoint.position, targetPosition, ref velocity, smoothTime);

        if (directCamera != null)
        {
            Vector3 cam = directCamera.transform.position;
            directCamera.transform.position = new Vector3(focusPoint.position.x, focusPoint.position.y, cam.z);
            if (targetOrtho > 0f)
                directCamera.orthographicSize = Mathf.MoveTowards(directCamera.orthographicSize, targetOrtho, zoomSpeed * Time.deltaTime);
        }
        else if (targetOrtho > 0f && orthoField != null)
        {
            float current = GetCinemachineOrtho();
            if (current > 0f && !Mathf.Approximately(current, targetOrtho))
                SetCinemachineOrtho(Mathf.MoveTowards(current, targetOrtho, zoomSpeed * Time.deltaTime));
        }
    }

    // ───────────── Cinemachine без прямої залежності від пакета ─────────────

    private bool TrySetupCinemachine()
    {
        System.Type type = cinemachineCamera.GetType();
        foreach (PropertyInfo p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (p.Name == "Follow" && p.PropertyType == typeof(Transform) && p.CanRead && p.CanWrite)
            {
                followProperty = p;
                break;
            }
        }
        if (followProperty == null)
        {
            Debug.LogWarning("CameraFocus: у " + type.Name + " немає властивості Follow — рухаю камеру напряму.");
            return false;
        }

        originalFollow = followProperty.GetValue(cinemachineCamera) as Transform;
        followProperty.SetValue(cinemachineCamera, focusPoint);

        lensField = type.GetField("Lens", BindingFlags.Public | BindingFlags.Instance);
        if (lensField != null)
        {
            orthoField = lensField.FieldType.GetField("OrthographicSize", BindingFlags.Public | BindingFlags.Instance);
            originalOrtho = GetCinemachineOrtho();
            targetOrtho = originalOrtho;
        }
        return true;
    }

    private float GetCinemachineOrtho()
    {
        if (lensField == null || orthoField == null) return -1f;
        object lens = lensField.GetValue(cinemachineCamera);
        return (float)orthoField.GetValue(lens);
    }

    private void SetCinemachineOrtho(float value)
    {
        if (lensField == null || orthoField == null) return;
        object lens = lensField.GetValue(cinemachineCamera);   // копія структури LensSettings
        orthoField.SetValue(lens, value);
        lensField.SetValue(cinemachineCamera, lens);
    }

    private static Behaviour FindCinemachineCamera()
    {
        foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
        {
            string n = b.GetType().Name;
            if (b.isActiveAndEnabled && (n == "CinemachineCamera" || n == "CinemachineVirtualCamera")) return b;
        }
        return null;
    }
}
