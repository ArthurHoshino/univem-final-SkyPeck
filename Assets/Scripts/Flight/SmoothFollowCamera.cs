using UnityEngine;

namespace BirdSimulator.Flight
{
    /// <summary>
    /// Câmera de perseguição cinemática suave para o pássaro estilo SkyPeck.
    /// Posicionada atrás e ligeiramente acima do pássaro para ampla visão do horizonte e do relevo.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SmoothFollowCamera : MonoBehaviour
    {
        [Header("Alvo")]
        public Transform target;

        [Header("Posicionamento")]
        [Tooltip("Distância atrás do pássaro.")]
        public float distance = 6.2f;

        [Tooltip("Altura em relação ao pássaro.")]
        public float height = 2.4f;

        [Tooltip("Velocidade de amortecimento da posição.")]
        public float positionDamping = 6.0f;

        [Tooltip("Velocidade de amortecimento da rotação.")]
        public float rotationDamping = 4.5f;

        [Header("Efeito de Velocidade (FOV Dinâmico)")]
        public float baseFOV = 62f;
        public float maxFOV = 74f;

        private Camera _cam;
        private BirdFlightController _flightCtrl;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (target != null)
            {
                _flightCtrl = target.GetComponent<BirdFlightController>();
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            UpdateCameraTransform();
            UpdateDynamicFOV();
        }

        private void UpdateCameraTransform()
        {
            Vector3 desiredPosition = target.position - (target.forward * distance) + (Vector3.up * height);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.deltaTime * positionDamping);

            Vector3 lookTarget = target.position + (target.forward * 4.0f);
            Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);

            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, Time.deltaTime * rotationDamping);
        }

        private void UpdateDynamicFOV()
        {
            if (_flightCtrl == null || _cam == null) return;

            float speedRatio = Mathf.InverseLerp(_flightCtrl.cruiseSpeed, _flightCtrl.maxDiveSpeed, _flightCtrl.CurrentSpeed);
            float targetFOV = Mathf.Lerp(baseFOV, maxFOV, speedRatio);

            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFOV, Time.deltaTime * 3.0f);
        }
    }
}
