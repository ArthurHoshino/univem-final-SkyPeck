using UnityEngine;

namespace BirdSimulator.Flight
{
    /// <summary>
    /// Controlador de voo refinado:
    /// - Ao planar, o pássaro perde altitude suave e continuamente (-1.0 m/s);
    /// - Cada batida de asas aplica um impulso de subida imediato (+3.8 m/s), ganhando altura perceptível;
    /// - Braços fechados ao corpo aumentam a queda para -5.0 m/s em mergulho rápido;
    /// - Zona morta generosa para garantir estabilidade e conforto.
    /// </summary>
    public class BirdFlightController : MonoBehaviour
    {
        [Header("Velocidade e Planeio")]
        [Tooltip("Velocidade normal de cruzeiro.")]
        public float cruiseSpeed = 16f;

        [Tooltip("Velocidade máxima atingida ao mergulhar.")]
        public float maxDiveSpeed = 26f;

        [Tooltip("Taxa de retorno à velocidade normal.")]
        public float speedRecoveryRate = 2.0f;

        [Header("Controle de Altitude (Subida e Queda)")]
        [Tooltip("Taxa contínua de descida ao planar suavemente (em m/s). O pássaro perde altura lentamente se não bater asas.")]
        public float naturalSinkRate = 1.0f;

        [Tooltip("Taxa de queda rápida ao fechar os braços (mergulho em m/s).")]
        public float diveSinkRate = 5.2f;

        [Tooltip("Impulso ascendente ganho a cada batida de asas (em m/s). Faz o pássaro subir claramente.")]
        public float flapLiftForce = 4.2f;

        [Tooltip("Tempo em que o efeito de sustentação da batida dura antes de voltar a cair lentamente.")]
        public float liftDecayRate = 2.0f;

        [Tooltip("Ângulo natural de visão descendente do bico ao planar (em graus).")]
        public float naturalGlidePitch = 6.0f;

        [Tooltip("Ângulo de mergulho com asas fechadas (em graus).")]
        public float divePitchAngle = 22.0f;

        [Header("Curvas Laterais")]
        [Tooltip("Velocidade de rotação ao virar (Yaw).")]
        public float yawTurnSpeed = 40f;

        [Tooltip("Inclinação máxima das asas ao virar (Roll / Banking).")]
        public float maxRollAngle = 45f;

        [Tooltip("Suavidade da rolagem das asas.")]
        public float rollSmoothness = 5f;

        [Header("Controles e Fallback")]
        public bool enableKeyboardFallback = true;

        [Header("Referências Visuais")]
        public Transform leftWing;
        public Transform rightWing;
        public TrailRenderer leftWingTrail;
        public TrailRenderer rightWingTrail;

        // Estado atual de voo
        public float CurrentSpeed { get; private set; }
        public bool IsDiving { get; private set; } = false;
        public bool IsGliding { get; private set; } = true;
        public float TargetTurnInput { get; set; } = 0f;

        // Variáveis internas
        public static BirdFlightController Instance { get; private set; }

        private float _currentYawAngle = 0f;
        private float _currentRoll = 0f;
        private float _currentPitch = 0f;
        private float _verticalVelocity = -1.0f;
        private float _flapTimer = 0f;
        private Vector3 _originalLeftWingRot;
        private Vector3 _originalRightWingRot;

        private void Awake()
        {
            Instance = this;

            // Garante em tempo de execução colisor generoso e Rigidbody cinemático
            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
            }
            if (col.radius < 3.5f)
            {
                col.radius = 3.5f;
            }

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        private void Start()
        {
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;

            CurrentSpeed = cruiseSpeed;
            Vector3 startEuler = transform.eulerAngles;
            _currentYawAngle = startEuler.y;
            _currentPitch = naturalGlidePitch;
            _verticalVelocity = -naturalSinkRate;

            if (leftWing != null) _originalLeftWingRot = leftWing.localEulerAngles;
            if (rightWing != null) _originalRightWingRot = rightWing.localEulerAngles;

            ConfigureTrails();
        }

        public void ResetToSpawn()
        {
            transform.position = _spawnPosition;
            transform.rotation = _spawnRotation;
            CurrentSpeed = cruiseSpeed;
            Vector3 startEuler = _spawnRotation.eulerAngles;
            _currentYawAngle = startEuler.y;
            _currentPitch = naturalGlidePitch;
            _currentRoll = 0f;
            _verticalVelocity = -naturalSinkRate;
            _flapTimer = 0f;
            TargetTurnInput = 0f;
            IsGliding = true;
            IsDiving = false;

            if (leftWingTrail != null) leftWingTrail.Clear();
            if (rightWingTrail != null) rightWingTrail.Clear();
        }

        private void ConfigureTrails()
        {
            if (leftWingTrail != null)
            {
                leftWingTrail.time = 0.45f;
                leftWingTrail.startWidth = 0.15f;
                leftWingTrail.endWidth = 0.01f;
            }
            if (rightWingTrail != null)
            {
                rightWingTrail.time = 0.45f;
                rightWingTrail.startWidth = 0.15f;
                rightWingTrail.endWidth = 0.01f;
            }
        }

        private void Update()
        {
            // Se o jogo estiver na tela inicial ou tela de fim de jogo, o pássaro fica suspenso e não se desloca
            if (BirdSimulator.Gameplay.GameScoreManager.Instance != null &&
                BirdSimulator.Gameplay.GameScoreManager.Instance.CurrentState != BirdSimulator.Gameplay.GameState.InFlight)
            {
                UpdateVisualFeedback();
                return;
            }

            HandleKeyboardInput();
            UpdateAerodynamics();
            ApplyMovement();
            UpdateVisualFeedback();
        }

        private void HandleKeyboardInput()
        {
            if (!enableKeyboardFallback) return;

            float keyTurn = Input.GetAxis("Horizontal");
            if (Mathf.Abs(keyTurn) > 0.05f)
            {
                TargetTurnInput = keyTurn;
            }

            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
            {
                SetDiving(true);
            }
            else if (Input.GetKeyUp(KeyCode.S) || Input.GetKeyUp(KeyCode.DownArrow))
            {
                SetDiving(false);
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                FlapWing();
            }
        }

        public void SetDiving(bool diving)
        {
            IsDiving = diving;
        }

        /// <summary>
        /// Aciona a batida de asas: o pássaro ganha velocidade vertical positiva (+ altitude).
        /// </summary>
        public void FlapWing()
        {
            // Impulso vertical forte para cima
            _verticalVelocity = flapLiftForce;
            _flapTimer = 0.50f;
            IsGliding = false;

            // Ganho de velocidade de cruzeiro
            CurrentSpeed = Mathf.Min(CurrentSpeed + 1.5f, maxDiveSpeed);
        }

        private void UpdateAerodynamics()
        {
            float dt = Time.deltaTime;

            if (IsDiving)
            {
                // Mergulho: cai rápido e acelera
                CurrentSpeed = Mathf.Lerp(CurrentSpeed, maxDiveSpeed, dt * 2.5f);
                _verticalVelocity = Mathf.Lerp(_verticalVelocity, -diveSinkRate, dt * 3.5f);
            }
            else
            {
                CurrentSpeed = Mathf.Lerp(CurrentSpeed, cruiseSpeed, dt * speedRecoveryRate);

                // A velocidade vertical decai naturalmente para a perda contínua de planeio (-naturalSinkRate)
                _verticalVelocity = Mathf.Lerp(_verticalVelocity, -naturalSinkRate, dt * liftDecayRate);
            }

            if (_flapTimer > 0f)
            {
                _flapTimer -= dt;
                if (_flapTimer <= 0f)
                {
                    IsGliding = true;
                }
            }
        }

        private void ApplyMovement()
        {
            float dt = Time.deltaTime;

            // 1. Curva lateral
            _currentYawAngle += TargetTurnInput * yawTurnSpeed * dt;

            // 2. Rolagem lateral das asas (Banking)
            float targetRoll = -TargetTurnInput * maxRollAngle;
            _currentRoll = Mathf.Lerp(_currentRoll, targetRoll, dt * rollSmoothness);
            if (Mathf.Abs(targetRoll) < 0.001f && Mathf.Abs(_currentRoll) < 0.08f)
            {
                _currentRoll = 0f;
            }

            // 3. Arfagem: se estiver subindo forte pela batida, o bico empina suavemente para cima;
            // se estiver caindo/planando, mantém leve inclinação para baixo para ver o solo
            float targetPitch;
            if (IsDiving)
            {
                targetPitch = divePitchAngle;
            }
            else if (_verticalVelocity > 0.5f)
            {
                targetPitch = -naturalGlidePitch * 0.8f; // Bico levemente para cima durante a subida
            }
            else
            {
                targetPitch = naturalGlidePitch; // Bico para baixo ao planar
            }

            _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, dt * 3.5f);
            transform.rotation = Quaternion.Euler(_currentPitch, _currentYawAngle, _currentRoll);

            // 4. Deslocamento com componente vertical real
            Vector3 forwardMove = transform.forward * CurrentSpeed;
            forwardMove.y = _verticalVelocity;

            transform.position += forwardMove * dt;
        }

        private void UpdateVisualFeedback()
        {
            if (leftWing == null || rightWing == null) return;

            Quaternion targetLeftRot;
            Quaternion targetRightRot;
            float rotSpeed;

            if (IsDiving)
            {
                // Mergulho: recolhe as asas para trás e para baixo
                targetLeftRot = Quaternion.Euler(_originalLeftWingRot + new Vector3(0, 35f, -15f));
                targetRightRot = Quaternion.Euler(_originalRightWingRot + new Vector3(0, -35f, 15f));
                rotSpeed = 8f;
            }
            else if (!IsGliding)
            {
                // Batendo asas: oscilação vertical fluida (eixo Z)
                float flapAngle = Mathf.Sin(Time.time * 24f) * 30f;
                targetLeftRot = Quaternion.Euler(_originalLeftWingRot + new Vector3(0, 0, flapAngle));
                targetRightRot = Quaternion.Euler(_originalRightWingRot + new Vector3(0, 0, -flapAngle));
                rotSpeed = 24f;
            }
            else
            {
                // Planando: asas 100% PARADAS na posição neutra de sustentação (sem giros de hélice)
                targetLeftRot = Quaternion.Euler(_originalLeftWingRot);
                targetRightRot = Quaternion.Euler(_originalRightWingRot);
                rotSpeed = 7f;
            }

            // Uso estrito de Quaternion.Slerp: elimina por completo o Euler Wrap-around (giro de 360°)
            leftWing.localRotation = Quaternion.Slerp(leftWing.localRotation, targetLeftRot, Time.deltaTime * rotSpeed);
            rightWing.localRotation = Quaternion.Slerp(rightWing.localRotation, targetRightRot, Time.deltaTime * rotSpeed);
        }

        public void SetTurnInput(float turn)
        {
            TargetTurnInput = Mathf.Clamp(turn, -1f, 1f);
        }

        private void OnTriggerEnter(Collider other)
        {
            var apple = other.GetComponent<BirdSimulator.Gameplay.CollectibleApple>()
                     ?? other.GetComponentInParent<BirdSimulator.Gameplay.CollectibleApple>()
                     ?? other.GetComponentInChildren<BirdSimulator.Gameplay.CollectibleApple>();

            if (apple != null)
            {
                apple.Collect();
            }
        }
    }
}
