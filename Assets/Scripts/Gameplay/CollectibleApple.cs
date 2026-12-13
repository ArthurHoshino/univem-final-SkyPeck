using System.Collections.Generic;
using UnityEngine;
using BirdSimulator.Flight;

namespace BirdSimulator.Gameplay
{
    /// <summary>
    /// Maçã colecionável estilo SkyPeck:
    /// - Modelo 3D ampliado e altamente visível no horizonte;
    /// - Feixe vertical de luz apontando para o céu;
    /// - Área de captura generosa (12 metros) com verificação de proximidade contínua e colisão física;
    /// - Som de chime e efeito visual de explosão ao coletar;
    /// - Atualização automática de pontuação no GameScoreManager e HUD.
    /// </summary>
    public class CollectibleApple : MonoBehaviour
    {
        [Header("Efeitos Visuais")]
        public float rotationSpeed = 65f;
        public float bobbingSpeed = 2.5f;
        public float bobbingHeight = 0.5f;

        [Header("Área de Captura")]
        [Tooltip("Raio de coleta generoso em metros. Ao entrar nessa área, a maçã é coletada com facilidade.")]
        public float collectionRadius = 12.0f;

        private Vector3 _startPosition;
        private Vector3 _originalScale;
        private bool _isCollected = false;
        private Transform _playerTransform;
        private static AudioClip _cachedChimeClip;
        private static readonly List<CollectibleApple> _allCollectibles = new List<CollectibleApple>();

        private void Awake()
        {
            _originalScale = transform.localScale;
            if (!_allCollectibles.Contains(this))
            {
                _allCollectibles.Add(this);
            }

            // Garante em tempo de execução que o colisor seja amplo
            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
            }
            col.isTrigger = true;
            if (col.radius < collectionRadius)
            {
                col.radius = collectionRadius;
            }

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }
            rb.isKinematic = true;
            rb.useGravity = false;

            // Assegura que colisores filhos sejam todos triggers
            foreach (var childCol in GetComponentsInChildren<Collider>())
            {
                childCol.isTrigger = true;
            }
        }

        private void Start()
        {
            _startPosition = transform.position;

            FindPlayerReference();
        }

        private void FindPlayerReference()
        {
            if (BirdFlightController.Instance != null)
            {
                _playerTransform = BirdFlightController.Instance.transform;
            }
            else
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) _playerTransform = p.transform;
            }
        }

        private void Update()
        {
            if (_isCollected) return;

            // Rotação contínua ao redor do próprio eixo
            transform.Rotate(0, rotationSpeed * Time.deltaTime, 0, Space.World);

            // Flutuação vertical suave (bobbing)
            float newY = _startPosition.y + Mathf.Sin(Time.time * bobbingSpeed) * bobbingHeight;
            transform.position = new Vector3(transform.position.x, newY, transform.position.z);

            // Verificação de proximidade direta (100% confiável, mesmo em altas velocidades)
            CheckProximityCollection();
        }

        private void CheckProximityCollection()
        {
            if (_playerTransform == null)
            {
                FindPlayerReference();
            }

            if (_playerTransform != null)
            {
                float distSq = (transform.position - _playerTransform.position).sqrMagnitude;
                if (distSq <= (collectionRadius * collectionRadius))
                {
                    Collect();
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            HandleTrigger(other);
        }

        public void HandleTrigger(Collider other)
        {
            if (_isCollected) return;

            // Verifica se o objeto que colidiu é o pássaro
            if (other.CompareTag("Player") || 
                other.GetComponentInParent<BirdFlightController>() != null ||
                other.GetComponent<BirdFlightController>() != null)
            {
                Collect();
            }
        }

        public void Collect()
        {
            if (_isCollected) return;
            _isCollected = true;

            // 1. Pontuação e Combo
            string fruitName = gameObject.name.Split('_')[0];
            if (GameScoreManager.Instance != null)
            {
                GameScoreManager.Instance.CollectFruit(fruitName);
            }
            else
            {
                GameScoreManager gsm = Object.FindAnyObjectByType<GameScoreManager>();
                if (gsm != null) gsm.CollectFruit(fruitName);
            }

            // 2. Som procedimental de coleta com modulação de tom pelo combo
            PlayChimeSound();

            // 3. Efeito visual de coleta e destruição
            StartCoroutine(CollectAnimationRoutine());
        }

        private System.Collections.IEnumerator CollectAnimationRoutine()
        {
            float duration = 0.25f;
            float elapsed = 0f;
            Vector3 originalScale = transform.localScale;

            // Desativa colisor imediatamente
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            // Expansão rápida e desaparecimento suave
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                transform.localScale = originalScale * (1f + t * 0.8f);
                yield return null;
            }

            gameObject.SetActive(false);
        }

        /// <summary>
        /// Restaura esta fruta para seu estado inicial para uma nova partida sem precisar recarregar a cena.
        /// </summary>
        public void ResetFruit()
        {
            StopAllCoroutines();
            _isCollected = false;
            transform.position = _startPosition;
            transform.localScale = _originalScale;

            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = true;

            gameObject.SetActive(true);
        }

        /// <summary>
        /// Restaura todas as frutas da cena atual em memória.
        /// </summary>
        public static void ResetAllCollectibles()
        {
            for (int i = _allCollectibles.Count - 1; i >= 0; i--)
            {
                if (_allCollectibles[i] == null)
                {
                    _allCollectibles.RemoveAt(i);
                }
                else
                {
                    _allCollectibles[i].ResetFruit();
                }
            }
        }

        private void OnDestroy()
        {
            _allCollectibles.Remove(this);
        }

        private void PlayChimeSound()
        {
            try
            {
                AudioClip clip = GetOrCreateChimeClip();
                if (clip != null)
                {
                    float pitch = GameScoreManager.Instance != null ? GameScoreManager.Instance.GetComboPitchMultiplier() : 1.0f;
                    GameObject audioGo = new GameObject("ChimeAudio");
                    audioGo.transform.position = transform.position;
                    AudioSource source = audioGo.AddComponent<AudioSource>();
                    source.clip = clip;
                    source.pitch = pitch;
                    source.volume = 1.0f;
                    source.spatialBlend = 0.0f; // Som direto nítido para o jogador
                    source.Play();
                    Destroy(audioGo, (clip.length / pitch) + 0.1f);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[CollectibleApple] Som opcional ignorado: {ex.Message}");
            }
        }

        private static AudioClip GetOrCreateChimeClip()
        {
            if (_cachedChimeClip != null) return _cachedChimeClip;

            int sampleRate = 44100;
            float duration = 0.32f;
            int totalSamples = (int)(sampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                // Nota 1 (E6: 1318.5Hz) nos primeiros 100ms, depois Nota 2 (A6: 1760.0Hz)
                float freq = t < 0.10f ? 1318.5f : 1760.0f;
                // Decaimento exponencial suave (som cristalino)
                float envelope = Mathf.Exp(-t * 9.5f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * envelope * 0.45f;
            }

            _cachedChimeClip = AudioClip.Create("SkyPeckChime", totalSamples, 1, sampleRate, false);
            _cachedChimeClip.SetData(samples, 0);
            return _cachedChimeClip;
        }
    }
}
