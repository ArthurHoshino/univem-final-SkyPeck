using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

using OpenCVForUnity.CoreModule;
using OpenCVForUnity.ImgprocModule;
using OpenCVForUnity.DnnModule;
using OpenCVForUnity.UnityIntegration;
using OpenCVForUnity.UnityIntegration.Worker.DnnModule.MediaPipe;
using BirdSimulator.Flight;

namespace BirdSimulator.Vision
{
    /// <summary>
    /// Controlador de visão MediaPipe refinado:
    /// 1. VOO RETO ABSOLUTO: Zona morta generosa (8.0° padrão) com retorno a 0.0 real e calibração por tecla 'C'.
    /// 2. MERGULHO NATURAL: Detecta braços fechados ao corpo por proporção de envergadura ou mãos no tronco.
    /// 3. BATIDA DE ASAS SUAVE: Detecção por ciclo de movimento com limiar calibrado (0.28f) sem esforço excessivo.
    /// 4. HUD DE FEEDBACK: Indica em tempo real o ângulo exato, voo reto, mergulho e batidas.
    /// </summary>
    public class BirdWebcamController : MonoBehaviour
    {
        [Header("Referências")]
        public BirdFlightController flightController;
        public RawImage previewRawImage;

        [Header("Configurações da Câmera")]
        public int requestedWidth = 640;
        public int requestedHeight = 480;
        public int requestedFPS = 30;
        public bool flipHorizontal = true;

        [Header("Controle de Curvas (Ombros Estáveis)")]
        [Tooltip("Sensibilidade da curva por inclinação.")]
        public float turnSensitivity = 2.0f;

        [Tooltip("Zona morta angular dos ombros (em graus). Enquanto os ombros estiverem nessa faixa, o pássaro voa 100% reto.")]
        [Range(3f, 20f)]
        public float shoulderDeadZoneAngle = 8.0f;

        [Tooltip("Offset angular para compensar inclinação da webcam ou postura natural. Pressione 'C' em jogo para zerar.")]
        public float rollAngleOffset = 0f;

        [Tooltip("Suavização da interpolação de curva.")]
        public float turnSmoothing = 7.0f;

        [Header("Detecção de Bater de Asas (Altitude)")]
        [Tooltip("Velocidade mínima de descida dos braços para registrar impulso de subida. Calibrado para movimentos confortáveis mesmo com braços levemente dobrados.")]
        [Range(0.08f, 0.40f)]
        public float flapVelocityThreshold = 0.18f;

        [Tooltip("Tempo mínimo de recarga entre batidas.")]
        public float flapCooldown = 0.22f;

        [Header("Detecção de Mergulho")]
        [Tooltip("Distância máxima entre pulsos e tronco em relação aos ombros para acionar mergulho (braços bem fechados ao corpo).")]
        public float diveChestDistanceThreshold = 0.85f;

        // Estado público
        public bool IsPoseDetected { get; private set; }
        public float CurrentRollAngle { get; private set; }
        public bool AreArmsTucked { get; private set; }
        public bool IsFlappingFeedback { get; private set; }

        // Variáveis internas
        private WebCamTexture _webCamTexture;
        private MediaPipePoseLandmarkerMultiBackend _poseLandmarker;
        private Mat _rgbaMat;
        private Mat _bgrMat;
        private Texture2D _previewTexture;
        private CancellationTokenSource _cts;

        private float _rawRollAngle = 0f;
        private float _lastFlapTime = 0f;
        private float _flapFeedbackTimer = 0f;
        private float _prevLeftArmY = 0f;
        private float _prevRightArmY = 0f;
        private bool _isFlapPrimed = false;
        private float _filteredTurn = 0f;
        private bool _isInitialized = false;
        private bool _isModelReady = false;

        private const string POSE_DETECTOR_PATH = "OpenCVForUnityExamples/dnn/mediapipe/pose_detector.onnx";
        private const string POSE_LANDMARKS_PATH = "OpenCVForUnityExamples/dnn/mediapipe/full_pose_landmarks_detector.onnx";

        // Índices anatômicos MediaPipe
        private const int NOSE = 0;
        private const int LEFT_SHOULDER = 11;
        private const int RIGHT_SHOULDER = 12;
        private const int LEFT_ELBOW = 13;
        private const int RIGHT_ELBOW = 14;
        private const int LEFT_WRIST = 15;
        private const int RIGHT_WRIST = 16;
        private const int LEFT_HIP = 23;
        private const int RIGHT_HIP = 24;

        // Cores SkyPeck
        private readonly Scalar COLOR_CYAN = new Scalar(0, 229, 255, 255);
        private readonly Scalar COLOR_YELLOW = new Scalar(255, 234, 0, 255);
        private readonly Scalar COLOR_FLAP = new Scalar(255, 60, 60, 255);
        private readonly Scalar COLOR_DIVE = new Scalar(0, 180, 255, 255);

        private async void Start()
        {
            _cts = new CancellationTokenSource();
            await InitializeMediaPipeAsync();
            InitializeWebcam();
        }

        private async Task InitializeMediaPipeAsync()
        {
            try
            {
                string detPath = await OpenCVForUnityEnv.GetFilePathAsync(POSE_DETECTOR_PATH, cancellationToken: _cts.Token);
                string lmPath = await OpenCVForUnityEnv.GetFilePathAsync(POSE_LANDMARKS_PATH, cancellationToken: _cts.Token);

                if (string.IsNullOrEmpty(detPath) || !File.Exists(detPath))
                    detPath = Path.Combine(Application.streamingAssetsPath, POSE_DETECTOR_PATH);

                if (string.IsNullOrEmpty(lmPath) || !File.Exists(lmPath))
                    lmPath = Path.Combine(Application.streamingAssetsPath, POSE_LANDMARKS_PATH);

                if (File.Exists(detPath) && File.Exists(lmPath))
                {
                    _poseLandmarker = new MediaPipePoseLandmarkerMultiBackend(
                        detPath,
                        lmPath,
                        MediaPipePoseLandmarkerMultiBackend.MediaPipePoseRunningMode.VIDEO,
                        numPoses: 1,
                        minPoseDetectionConfidence: 0.5f,
                        minPosePresenceConfidence: 0.5f,
                        minTrackingConfidence: 0.5f,
                        outputSegmentationMasks: false,
                        dnnBackend: Dnn.DNN_BACKEND_OPENCV,
                        dnnTarget: Dnn.DNN_TARGET_CPU);

                    _isModelReady = true;
                    Debug.Log("[BirdWebcamController] MediaPipe Pose Landmarker pronto!");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BirdWebcamController] Erro no MediaPipe: {ex.Message}");
            }
        }

        private void InitializeWebcam()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            if (devices.Length == 0) return;

            _webCamTexture = new WebCamTexture(devices[0].name, requestedWidth, requestedHeight, requestedFPS);
            _webCamTexture.Play();
        }

        public void CalibrateCenter()
        {
            rollAngleOffset = _rawRollAngle;
            _filteredTurn = 0f;
            if (flightController != null)
            {
                flightController.SetTurnInput(0f);
            }
            Debug.Log($"[BirdWebcamController] Centro calibrado! Offset = {rollAngleOffset:F1}°");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.C))
            {
                CalibrateCenter();
            }

            if (_flapFeedbackTimer > 0f)
            {
                _flapFeedbackTimer -= Time.deltaTime;
                IsFlappingFeedback = _flapFeedbackTimer > 0f;
            }

            if (_webCamTexture == null || !_webCamTexture.isPlaying || !_webCamTexture.didUpdateThisFrame)
            {
                return;
            }

            if (!_isInitialized)
            {
                InitMats(_webCamTexture.width, _webCamTexture.height);
            }

            ProcessCurrentFrame();
        }

        private void InitMats(int width, int height)
        {
            _rgbaMat = new Mat(height, width, CvType.CV_8UC4);
            _bgrMat = new Mat(height, width, CvType.CV_8UC3);

            if (previewRawImage != null)
            {
                _previewTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                previewRawImage.texture = _previewTexture;
            }

            _isInitialized = true;
        }

        private void ProcessCurrentFrame()
        {
            OpenCVMatUnityUtils.WebCamTextureToMat(_webCamTexture, _rgbaMat, true, 0);

            if (flipHorizontal)
            {
                Core.flip(_rgbaMat, _rgbaMat, 1);
            }

            if (_isModelReady && _poseLandmarker != null)
            {
                Imgproc.cvtColor(_rgbaMat, _bgrMat, Imgproc.COLOR_RGBA2BGR);

                Mat[] results = _poseLandmarker.Detect(_bgrMat, useCopyOutput: true);
                if (results != null && results.Length > 0 && results[0] != null && !results[0].empty())
                {
                    ProcessPose(results[0]);
                }
                else
                {
                    ResetPose();
                }

                if (results != null)
                {
                    for (int i = 0; i < results.Length; i++)
                    {
                        results[i]?.Dispose();
                    }
                }
            }

            if (previewRawImage != null && _previewTexture != null)
            {
                OpenCVMatUnityUtils.MatToTexture2D(_rgbaMat, _previewTexture);
            }
        }

        private void ProcessPose(Mat landmarkMat)
        {
            Span<MediaPipePoseLandmarkerMultiBackend.PoseLandmarkerEstimationData> dataSpan =
                _poseLandmarker.ToStructuredDataAsSpan(landmarkMat);

            if (dataSpan.Length == 0)
            {
                ResetPose();
                return;
            }

            bool isFirstTrackingFrame = !IsPoseDetected;
            IsPoseDetected = true;
            ref readonly MediaPipePoseLandmarkerMultiBackend.PoseLandmarkerEstimationData poseData = ref dataSpan[0];
            ReadOnlySpan<OpenCVForUnity.Extensions.Vec5f> lm = poseData.GetNormLandmarks();

            int w = _rgbaMat.cols();
            int h = _rgbaMat.rows();

            Vector2 nose = new Vector2(lm[NOSE].Item1, lm[NOSE].Item2);
            Vector2 lShoulder = new Vector2(lm[LEFT_SHOULDER].Item1, lm[LEFT_SHOULDER].Item2);
            Vector2 rShoulder = new Vector2(lm[RIGHT_SHOULDER].Item1, lm[RIGHT_SHOULDER].Item2);
            Vector2 lElbow = new Vector2(lm[LEFT_ELBOW].Item1, lm[LEFT_ELBOW].Item2);
            Vector2 rElbow = new Vector2(lm[RIGHT_ELBOW].Item1, lm[RIGHT_ELBOW].Item2);
            Vector2 lWrist = new Vector2(lm[LEFT_WRIST].Item1, lm[LEFT_WRIST].Item2);
            Vector2 rWrist = new Vector2(lm[RIGHT_WRIST].Item1, lm[RIGHT_WRIST].Item2);
            Vector2 lHip = new Vector2(lm[LEFT_HIP].Item1, lm[LEFT_HIP].Item2);
            Vector2 rHip = new Vector2(lm[RIGHT_HIP].Item1, lm[RIGHT_HIP].Item2);

            // Escala anatômica de referência
            float shoulderSpan = Mathf.Max(Vector2.Distance(lShoulder, rShoulder), 0.05f);
            Vector2 chestCenter = (lShoulder + rShoulder) * 0.5f;

            // --- 1. DETECÇÃO ROBUSTA DE MERGULHO (DIVE) ---
            // Mede a abertura dos pulsos e cotovelos em relação à largura dos ombros
            float wristSpan = Mathf.Abs(lWrist.x - rWrist.x) / shoulderSpan;
            float elbowSpan = Mathf.Abs(lElbow.x - rElbow.x) / shoulderSpan;
            float avgHandToChest = (Vector2.Distance(lWrist, chestCenter) + Vector2.Distance(rWrist, chestCenter)) * 0.5f / shoulderSpan;

            // Mergulho ativa se os braços estiverem realmente fechados ao tronco (costelas/quadris/peito)
            // Não ativa se o jogador apenas mantiver os braços levemente dobrados dentro da câmera
            bool armsTuckedNarrow = (wristSpan < 1.15f && elbowSpan < 1.25f);
            bool handsNearTorso = (avgHandToChest < diveChestDistanceThreshold) && (elbowSpan < 1.30f);
            bool wingsTight = wristSpan < 0.95f;

            AreArmsTucked = armsTuckedNarrow || handsNearTorso || wingsTight;
            if (flightController != null)
            {
                flightController.SetDiving(AreArmsTucked);
            }

            // --- 2. CÁLCULO DE CURVAS (ROLL & YAW) POR OMBROS ESTÁVEIS ---
            Vector2 leftP = lShoulder.x < rShoulder.x ? lShoulder : rShoulder;
            Vector2 rightP = lShoulder.x < rShoulder.x ? rShoulder : lShoulder;

            float deltaX = rightP.x - leftP.x;
            float deltaY = rightP.y - leftP.y; // Y cresce para baixo na imagem
            _rawRollAngle = Mathf.Atan2(deltaY, deltaX) * Mathf.Rad2Deg;

            // Aplica offset de calibração
            float rollAngle = _rawRollAngle - rollAngleOffset;
            CurrentRollAngle = rollAngle;

            float rawTurn = 0f;
            // Se a inclinação dos ombros estiver dentro da margem de descanso, VOO É 100% RETO!
            if (Mathf.Abs(rollAngle) <= shoulderDeadZoneAngle)
            {
                rawTurn = 0f;
                _filteredTurn = Mathf.MoveTowards(_filteredTurn, 0f, Time.deltaTime * 10.0f);
                if (Mathf.Abs(_filteredTurn) < 0.008f)
                {
                    _filteredTurn = 0f;
                }
            }
            else
            {
                float excess = Mathf.Sign(rollAngle) * (Mathf.Abs(rollAngle) - shoulderDeadZoneAngle);
                rawTurn = (excess / 16f) * turnSensitivity;
                _filteredTurn = Mathf.Lerp(_filteredTurn, Mathf.Clamp(rawTurn, -1f, 1f), Time.deltaTime * turnSmoothing);
            }

            if (flightController != null)
            {
                flightController.SetTurnInput(_filteredTurn);
            }

            // --- 3. DETECÇÃO DE BATER DE ASAS (FLAP) EM COORDENADAS RELATIVAS AO TRONCO ---
            // Vetor normal apontando para cima ao longo da espinha dorsal (perpendicular à linha dos ombros):
            // Em coordenadas de imagem (Y cresce para baixo), o vetor perpendicular que aponta para a cabeça é (shDir.y, -shDir.x)
            Vector2 shDelta = rShoulder - lShoulder;
            Vector2 shDir = shDelta.normalized;
            Vector2 spineUp = new Vector2(shDir.y, -shDir.x);

            // Vetores dos braços partindo de cada ombro
            Vector2 vLWrist = lWrist - lShoulder;
            Vector2 vLElbow = lElbow - lShoulder;
            Vector2 vRWrist = rWrist - rShoulder;
            Vector2 vRElbow = rElbow - rShoulder;

            // Posição vertical dos braços projetada no eixo do tronco (Spine Up):
            // Ao inclinar/girar o corpo, a linha dos ombros e os braços inclinam juntos, mantendo a projeção CONSTANTE (imune ao giro!)
            float currentLeftArmY = Vector2.Dot(vLWrist, spineUp) * 0.5f + Vector2.Dot(vLElbow, spineUp) * 0.5f;
            float currentRightArmY = Vector2.Dot(vRWrist, spineUp) * 0.5f + Vector2.Dot(vRElbow, spineUp) * 0.5f;

            // Altura média dos braços relativa ao tronco (0 = na altura dos ombros, > 0 = acima dos ombros)
            float avgArmHeight = (currentLeftArmY + currentRightArmY) * 0.5f;

            // Prepara a batida quando os braços sobem um pouco em relação ao próprio corpo
            if (avgArmHeight > -0.08f && !AreArmsTucked)
            {
                _isFlapPrimed = true;
            }

            if (isFirstTrackingFrame)
            {
                _prevLeftArmY = currentLeftArmY;
                _prevRightArmY = currentRightArmY;
            }

            // Velocidade descendente dos braços em relação ao tronco (em unidades/segundo)
            float leftDownVel = isFirstTrackingFrame ? 0f : (_prevLeftArmY - currentLeftArmY) / Mathf.Max(Time.deltaTime, 0.001f);
            float rightDownVel = isFirstTrackingFrame ? 0f : (_prevRightArmY - currentRightArmY) / Mathf.Max(Time.deltaTime, 0.001f);

            // Bater asas é um movimento bilateral simétrico (ambos os braços descem juntos ao longo do corpo).
            // Em giros/curvas do corpo, um braço sobe e o outro desce (velocidades opostas), gerando avgDownVel próximo de zero!
            float avgDownVel = (leftDownVel + rightDownVel) * 0.5f;
            bool isSymmetricDownstroke = (leftDownVel > -0.06f && rightDownVel > -0.06f);

            // Limiar adaptativo: se os braços foram pré-erguidos, o disparo é super suave
            float triggerThreshold = _isFlapPrimed ? flapVelocityThreshold : (flapVelocityThreshold * 1.35f);

            bool isFlapping = (avgDownVel > triggerThreshold)
                              && isSymmetricDownstroke
                              && (Time.time - _lastFlapTime) > flapCooldown
                              && !AreArmsTucked;

            if (isFlapping)
            {
                _lastFlapTime = Time.time;
                _isFlapPrimed = false;
                _flapFeedbackTimer = 0.38f;
                IsFlappingFeedback = true;

                if (flightController != null)
                {
                    flightController.FlapWing();
                }
            }

            _prevLeftArmY = currentLeftArmY;
            _prevRightArmY = currentRightArmY;

            // --- 4. RENDERIZAÇÃO DO ESQUELETO ---
            DrawSkyPeckSkeleton(w, h, nose, lShoulder, rShoulder, lElbow, rElbow, lWrist, rWrist, lHip, rHip, IsFlappingFeedback);
        }

        private void DrawSkyPeckSkeleton(int w, int h, Vector2 nose, Vector2 lShoulder, Vector2 rShoulder,
                                         Vector2 lElbow, Vector2 rElbow, Vector2 lWrist, Vector2 rWrist,
                                         Vector2 lHip, Vector2 rHip, bool isFlapping)
        {
            Scalar lineColor = isFlapping ? COLOR_FLAP : (AreArmsTucked ? COLOR_DIVE : COLOR_CYAN);
            int thickness = 3;

            DrawLine(lWrist, lElbow, w, h, lineColor, thickness);
            DrawLine(lElbow, lShoulder, w, h, lineColor, thickness);
            DrawLine(lShoulder, rShoulder, w, h, lineColor, thickness);
            DrawLine(rShoulder, rElbow, w, h, lineColor, thickness);
            DrawLine(rElbow, rWrist, w, h, lineColor, thickness);

            Vector2 neck = (lShoulder + rShoulder) * 0.5f;
            DrawLine(nose, neck, w, h, lineColor, thickness);
            DrawLine(lShoulder, lHip, w, h, lineColor, thickness);
            DrawLine(rShoulder, rHip, w, h, lineColor, thickness);
            DrawLine(lHip, rHip, w, h, lineColor, thickness);

            Scalar jointColor = COLOR_YELLOW;
            DrawNode(nose, w, h, jointColor, 5);
            DrawNode(neck, w, h, jointColor, 5);
            DrawNode(lShoulder, w, h, jointColor, 6);
            DrawNode(rShoulder, w, h, jointColor, 6);
            DrawNode(lElbow, w, h, jointColor, 5);
            DrawNode(rElbow, w, h, jointColor, 5);
            DrawNode(lWrist, w, h, isFlapping ? COLOR_FLAP : jointColor, 7);
            DrawNode(rWrist, w, h, isFlapping ? COLOR_FLAP : jointColor, 7);
            DrawNode(lHip, w, h, jointColor, 5);
            DrawNode(rHip, w, h, jointColor, 5);

            // Indicador de Status com Folga
            bool isStraightFlight = Mathf.Abs(CurrentRollAngle) <= shoulderDeadZoneAngle;
            string turnInfo = isStraightFlight ? $"VOO RETO ({CurrentRollAngle:+0.0;-0.0;0.0}°)"
                            : (CurrentRollAngle > 0 ? $"CURVA DIR (+{CurrentRollAngle:F1}°)" : $"CURVA ESQ ({CurrentRollAngle:F1}°)");
            string stateInfo = AreArmsTucked ? "MERGULHO (ASAS FECHADAS)" : (isFlapping ? "BATIDA DE ASAS (+ALTURA)" : "PLANANDO");

            Scalar statusColor = AreArmsTucked ? COLOR_DIVE : (isFlapping ? COLOR_FLAP : (isStraightFlight ? new Scalar(0, 255, 120, 255) : COLOR_CYAN));
            Imgproc.putText(_rgbaMat, $"{turnInfo} | {stateInfo}", new OpenCVForUnity.CoreModule.Point(15, 28),
                Imgproc.FONT_HERSHEY_DUPLEX, 0.48, statusColor, 1);
            Imgproc.putText(_rgbaMat, "[Tecla 'C': calibrar centro zero]", new OpenCVForUnity.CoreModule.Point(15, 50),
                Imgproc.FONT_HERSHEY_DUPLEX, 0.38, new Scalar(220, 220, 220, 255), 1);
        }

        private void DrawLine(Vector2 p1, Vector2 p2, int w, int h, Scalar color, int thickness)
        {
            Imgproc.line(_rgbaMat,
                new OpenCVForUnity.CoreModule.Point(p1.x * w, p1.y * h),
                new OpenCVForUnity.CoreModule.Point(p2.x * w, p2.y * h),
                color, thickness, Imgproc.LINE_AA, 0);
        }

        private void DrawNode(Vector2 p, int w, int h, Scalar color, int radius)
        {
            Imgproc.circle(_rgbaMat,
                new OpenCVForUnity.CoreModule.Point(p.x * w, p.y * h),
                radius, color, -1, Imgproc.LINE_AA, 0);
        }

        private void ResetPose()
        {
            IsPoseDetected = false;
            _filteredTurn = Mathf.MoveTowards(_filteredTurn, 0f, Time.deltaTime * 6f);
            if (Mathf.Abs(_filteredTurn) < 0.01f)
            {
                _filteredTurn = 0f;
            }

            if (flightController != null && !flightController.enableKeyboardFallback)
            {
                flightController.SetTurnInput(0f);
                flightController.SetDiving(false);
            }
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();

            if (_webCamTexture != null && _webCamTexture.isPlaying)
            {
                _webCamTexture.Stop();
                Destroy(_webCamTexture);
            }

            _poseLandmarker?.Dispose();
            _rgbaMat?.Dispose();
            _bgrMat?.Dispose();

            if (_previewTexture != null)
            {
                Destroy(_previewTexture);
            }
        }
    }
}
