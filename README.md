# 🦅 SkyPeck — Simulador de Voo 3D Controlado por Visão Computacional

> **Univem — Ciência da Computação**

Simulador de voo 3D em terceira pessoa desenvolvido em **Unity 6 LTS (C#)** no qual o jogador controla um pássaro de origami em um mundo aberto *low-poly* utilizando exclusivamente os movimentos do próprio corpo capturados por uma **webcam comum**, via **OpenCV for Unity** e **MediaPipe Pose Landmarker (ONNX)**.

O objetivo é explorar o céu e coletar **16 frutas variadas** antes do término do cronômetro, encadeando sequências rápidas (*combos*) para maximizar a pontuação e registrar recordes no ranking da dificuldade selecionada.

---

## 🎮 Funcionalidades Principais

### Controle Corporal por Webcam
| Ação no Jogo | Movimento na Webcam | Comportamento do Pássaro |
| :--- | :--- | :--- |
| **Voo Reto / Planeio** | Ombros nivelados e braços abertos (ou levemente flexionados) e parados | Sustentação estável com asas paradas e descida suave natural (`-1.0 m/s`) |
| **Curvas (Esq. / Dir.)** | Inclinação lateral do tronco/ombros | Curva suave em *Yaw* com inclinação lateral das asas (*Banking / Roll*) |
| **Subida (Bater Asas)** | Movimento descendente simultâneo de ambos os braços | Impulso vertical positivo (`+4.2 m/s`) com animação articulada das asas |
| **Mergulho (Dive)** | Recolher os braços junto ao tronco/costelas | Asas fechadas para trás e aceleração rápida em descida (até `26 m/s`) |

### Atalhos e Fallback de Teclado
* **`C`**: Calibra o ângulo central (zero) dos ombros para compensar postura ou inclinação da webcam.
* **`H`**: Exibe ou oculta a janela da webcam (PiP) no canto inferior direito.
* **Teclado (opcional):** `A`/`D` ou `←`/`→` para virar, `Espaço` para bater asas e `S`/`↓` para mergulhar.

### Progressão, Dificuldades e Ranking
* **Identificação do Piloto:** Tela inicial pré-voo para digitar o nome do jogador e consultar os recordes antes de decolar.
* **3 Níveis de Dificuldade:**
  * **Fácil:** 5 minutos (300s)
  * **Médio:** 3,5 minutos (210s)
  * **Difícil:** 2 minutos (120s)
* **Sistema de Combos (Sequência Temporal):** Coletar uma fruta inicia/renova uma janela de **12 segundos**. Coletar outra fruta dentro do intervalo eleva o combo (`x2`, `x3`, `x4`...), adiciona bônus cumulativos e aumenta o tom (*pitch*) do efeito sonoro procedural.
* **Cálculo da Pontuação Final:**
  $$\text{Total} = (\text{Frutas} \times 500) + \sum((\text{Combo} - 1) \times 150) + (\lfloor\text{Segundos Restantes}\rfloor \times 25)$$
* **Leaderboard Persistente por Dificuldade:** Salvo em JSON local (`Application.persistentDataPath/sky_peck_leaderboard.json`), com tabelas independentes para Fácil, Médio e Difícil.

---

## 🧠 Técnicas e Tecnologias Utilizadas

* **Unity 6 LTS (C#)** — Motor 3D, física cinemática (`ContinuousSpeculative`), UI e automação de cena via Editor Scripting.
* **OpenCV for Unity + MediaPipe Pose (ONNX)** — Rastreamento em tempo real de *landmarks* anatômicos (ombros, cotovelos, pulsos, quadris e nariz) e renderização do esqueleto sobre o feed da webcam.
* **Projeção Vetorial no Eixo da Coluna (`Vector2.Dot`) + Simetria Bilateral** — Desacopla completamente a inclinação do corpo em curvas do movimento real de bater de asas, evitando falsos disparos.
* **Animação Articulada com `Quaternion.Slerp`** — Elimina problemas de *Euler wrap-around* nas asas do pássaro de origami.
* **Áudio Procedural (`AudioClip.Create`)** — Efeito sonoro de sino sintetizado matematicamente via ondas senoidais com decaimento exponencial e modulação de *pitch* conforme o combo.
* **Documentação Técnica:** Disponível em formato web responsivo em [`documentacao_projeto.html`](documentacao_projeto.html).

---

## 🚀 Como Executar o Projeto

### Pré-requisitos
* **Unity 6 LTS** (`6000.6.7f1` ou compatível)
* **Webcam** conectada ao computador
* Pacote **OpenCV for Unity** (Asset Store) — não incluído neste repositório devido ao tamanho (>2,5 GB) e licença de terceiros.

### Passo a passo
1. **Clone o repositório:**
   ```bash
   git clone https://github.com/SEU-USUARIO/SEU-REPOSITORIO.git
   ```
2. **Abra o projeto no Unity Hub** apontando para a pasta clonada.
3. **Importe o pacote *OpenCV for Unity*** (via *Package Manager > My Assets* ou `.unitypackage`) para dentro de `Assets/OpenCVForUnity/`.
   > Os modelos ONNX do MediaPipe (`pose_detector.onnx` e `full_pose_landmarks_detector.onnx`) já estão configurados em `Assets/StreamingAssets/`.
4. **Abra a cena principal:** `Assets/Scenes/CenaPassaro.unity`.
   * *(Opcional)* Caso queira regenerar toda a cena proceduralmente, utilize o menu superior: **`Tools > Bird Simulator > Configurar Cena Completa (Setup Scene)`**.
5. **Pressione Play ▶️**, digite seu nome, escolha a dificuldade e clique em **`▶ DECOLAR (INICIAR VOO)`**.

---

## 📁 Estrutura Principal do Projeto

```text
├── Assets/
│   ├── Models/
│   │   ├── OrigamiBird/          # Malhas articuladas do pássaro (corpo e asas)
│   │   └── FoodPack/             # 7 modelos low-poly de frutas centralizados (.obj)
│   ├── Scenes/
│   │   └── CenaPassaro.unity     # Cena principal do simulador
│   ├── Scripts/
│   │   ├── Editor/BirdSceneBuilder.cs          # Gerador procedural da cena
│   │   ├── Flight/BirdFlightController.cs      # Aerodinâmica e animação das asas
│   │   ├── Flight/SmoothFollowCamera.cs        # Câmera de perseguição suave
│   │   ├── Gameplay/CollectibleApple.cs        # Coleta híbrida e áudio procedural
│   │   ├── Gameplay/GameScoreManager.cs        # Estados, combos e pontuação
│   │   ├── Gameplay/LeaderboardManager.cs      # Ranking persistente em JSON
│   │   ├── OpenCV/BirdWebcamController.cs      # Visão computacional (MediaPipe)
│   │   └── UI/HUDController.cs                 # Telas pré-voo, HUD, créditos e fim
│   └── StreamingAssets/          # Modelos ONNX do MediaPipe Pose
├── Packages/
├── ProjectSettings/
├── documentacao_projeto.html     # Documentação responsiva de apresentação
└── README.md
```

---

## 👥 Integrantes do Projeto

Projeto desenvolvido no curso de **Ciência da Computação — Univem**:

* **Arthur Hoshino**
* **Fernando Isaac**
* **Guilherme Piantamar**
* **João Henrique**
* **Nikolas Dalton**
