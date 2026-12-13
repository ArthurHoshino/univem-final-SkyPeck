#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using BirdSimulator.Flight;
using BirdSimulator.Vision;
using BirdSimulator.UI;
using BirdSimulator.Gameplay;

namespace BirdSimulator.Editor
{
    /// <summary>
    /// Gerador de cena completo estilizado:
    /// - Câmera do jogador (PiP) posicionada com precisão no CANTO INFERIOR DIREITO;
    /// - Pássaro verde com asas articuladas, Rigidbody cinemático e TrailRenderer de vento nas pontas;
    /// - Mapa aberto Low Poly com montanhas, árvores estilizadas e torres medievais;
    /// - Maçãs 3D com tamanho ampliado (3.5m) e colisor generoso (2.5m) para coleta fluida;
    /// - HUD com contador de maçãs (🍎 0/16) e cronômetro REC.
    /// </summary>
    public static class BirdSceneBuilder
    {
        [MenuItem("Tools/Bird Simulator/Configurar Cena Completa (Setup Scene)")]
        public static void SetupCompleteScene()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Undo.SetCurrentGroupName("Setup SkyPeck Simulator Scene");
            int group = Undo.GetCurrentGroup();

            // 1. Gerenciador de Jogo / Pontuação
            SetupGameScoreManager();

            // 2. Iluminação e Ambiente Quente (Dawn over the hills)
            SetupEnvironment();

            // 3. Mundo Aberto Low Poly: Terreno, Árvores e Torres
            GameObject world = SetupOpenWorld();

            // 4. Frutas e Comidas Colecionáveis Variadas com Feixes de Luz
            SetupCollectibleApples(world);

            // 5. Pássaro Estilizado com Rigidbody e Rastros de Vento (TrailRenderer)
            GameObject bird = CreateSkyPeckBird(new Vector3(0, 45f, 0));

            // 6. Câmera de Perseguição Suave
            SetupFollowCamera(bird);

            // 7. Interface UI e Webcam no Canto Inferior Direito
            SetupVisionAndUI(bird);

            Undo.CollapseUndoOperations(group);
            EditorUtility.DisplayDialog("Simulador SkyPeck",
                "Cena configurada com sucesso!\n\n" +
                "• Variedade de comidas (Maçã, Banana, Laranja, Limão, Pêra, Melancia e Abóbora) espalhadas pelo céu com feixes de luz coloridos.\n" +
                "• Modelos 3D low-poly centralizados com materiais e colisão generosa de 12m.\n" +
                "• Contabilidade de pontuação 🍎 0/16 ativa.\n\n" +
                "Pressione PLAY no Unity para voar!", "OK");
        }

        private static Material CreateSafeMaterial(Color color, bool isUnlit = false)
        {
            Shader shader = null;
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                shader = isUnlit 
                    ? Shader.Find("Universal Render Pipeline/Unlit") 
                    : Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            }

            if (shader == null)
            {
                shader = isUnlit ? Shader.Find("Unlit/Color") : Shader.Find("Standard");
            }
            if (shader == null) shader = Shader.Find("Diffuse");

            Material mat;
            if (shader != null)
            {
                mat = new Material(shader);
            }
            else
            {
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mat = new Material(temp.GetComponent<Renderer>().sharedMaterial);
                Object.DestroyImmediate(temp);
            }

            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);

            return mat;
        }

        private static void SetupGameScoreManager()
        {
            GameScoreManager gsm = Object.FindAnyObjectByType<GameScoreManager>();
            if (gsm == null)
            {
                GameObject go = new GameObject("GameScoreManager");
                go.AddComponent<GameScoreManager>();
                Undo.RegisterCreatedObjectUndo(go, "Create GameScoreManager");
            }
            else
            {
                gsm.RestartGame();
            }
        }

        private static void SetupEnvironment()
        {
#if UNITY_2023_1_OR_NEWER
            Light dirLight = Object.FindAnyObjectByType<Light>();
#else
            Light dirLight = Object.FindObjectOfType<Light>();
#endif
            if (dirLight == null)
            {
                GameObject lightGo = new GameObject("Directional Light");
                dirLight = lightGo.AddComponent<Light>();
                dirLight.type = LightType.Directional;
                dirLight.intensity = 1.25f;
                lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                Undo.RegisterCreatedObjectUndo(lightGo, "Create Directional Light");
            }

            dirLight.color = new Color(1.0f, 0.95f, 0.88f);
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.62f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.82f, 0.88f, 0.82f);
            RenderSettings.fogDensity = 0.0018f;
        }

        private const int TOTAL_FOOD_COUNT = 16;

        private static Vector2 GetFruitPositionXZ(int index, int total)
        {
            float angle = (index / (float)total) * Mathf.PI * 2f;
            float dist = 110f + (index * 14f);
            return new Vector2(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist);
        }

        private static bool IsPositionClear(float x, float z, float objectRadius, Vector2[] fruitPositions, Vector3[] placedTowers, int placedCount, float fruitMargin, float towerMargin)
        {
            // Mantém a área de decolagem (0, 0) livre
            if (Mathf.Sqrt(x * x + z * z) < objectRadius + 80f) return false;

            // Garante folga generosa em relação a todas as frutas
            for (int f = 0; f < fruitPositions.Length; f++)
            {
                float dx = x - fruitPositions[f].x;
                float dz = z - fruitPositions[f].y;
                float minDist = objectRadius + fruitMargin;
                if ((dx * dx + dz * dz) < (minDist * minDist)) return false;
            }

            // Evita sobreposição entre torres
            for (int t = 0; t < placedCount; t++)
            {
                float dx = x - placedTowers[t].x;
                float dz = z - placedTowers[t].y;
                float minDist = objectRadius + placedTowers[t].z + towerMargin;
                if ((dx * dx + dz * dz) < (minDist * minDist)) return false;
            }

            return true;
        }

        private static GameObject SetupOpenWorld()
        {
            GameObject oldLegacyWorld = GameObject.Find("OpenWorld_Environment");
            if (oldLegacyWorld != null) Object.DestroyImmediate(oldLegacyWorld);

            GameObject worldRoot = GameObject.Find("SkyPeck_World");
            if (worldRoot != null) Object.DestroyImmediate(worldRoot);

            worldRoot = new GameObject("SkyPeck_World");
            Undo.RegisterCreatedObjectUndo(worldRoot, "Create SkyPeck World");

            // Chão Verde Suave
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(worldRoot.transform);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(350, 1, 350);

            Material groundMat = CreateSafeMaterial(new Color(0.48f, 0.68f, 0.38f));
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            Material hillMat = CreateSafeMaterial(new Color(0.42f, 0.62f, 0.34f));
            Material trunkMat = CreateSafeMaterial(new Color(0.52f, 0.35f, 0.22f));
            Material foliageMat1 = CreateSafeMaterial(new Color(0.40f, 0.78f, 0.45f));
            Material foliageMat2 = CreateSafeMaterial(new Color(0.65f, 0.88f, 0.60f));
            Material towerStoneMat = CreateSafeMaterial(new Color(0.45f, 0.45f, 0.52f));
            Material towerRoofMat = CreateSafeMaterial(new Color(0.85f, 0.28f, 0.22f));
            Material giantTowerMat = CreateSafeMaterial(new Color(0.40f, 0.35f, 0.30f));

            // Pré-calcula as posições das frutas para impedir que qualquer torre fique sobre elas
            Vector2[] fruitPositions = new Vector2[TOTAL_FOOD_COUNT];
            for (int i = 0; i < TOTAL_FOOD_COUNT; i++)
            {
                fruitPositions[i] = GetFruitPositionXZ(i, TOTAL_FOOD_COUNT);
            }

            int giantTowerCount = 15;
            int medievalTowerCount = 6;
            Vector3[] placedTowers = new Vector3[giantTowerCount + medievalTowerCount]; // (x, z, radius)
            int placedTowerCount = 0;

            // Grandes Torres / Monólitos de Pedra distribuídos no horizonte (sem sobrepor frutas)
            for (int i = 0; i < giantTowerCount; i++)
            {
                float diameter = Random.Range(32f, 68f);
                float radius = diameter * 0.5f;
                float halfHeight = Random.Range(40f, 88f);
                float baseAngle = (i / (float)giantTowerCount) * Mathf.PI * 2f;

                float chosenX = 0f;
                float chosenZ = 0f;
                bool found = false;

                for (int attempt = 0; attempt < 40; attempt++)
                {
                    // 1/3 no anel intermediário (210m-350m) e 2/3 no horizonte externo (390m-620m)
                    bool useInnerRing = (i % 3 == 0) && (attempt < 15);
                    float dist = useInnerRing ? Random.Range(210f, 350f) : Random.Range(390f, 620f);
                    float angle = baseAngle + Random.Range(-0.22f, 0.22f) + (attempt * 0.05f);
                    float cx = Mathf.Cos(angle) * dist;
                    float cz = Mathf.Sin(angle) * dist;

                    if (IsPositionClear(cx, cz, radius, fruitPositions, placedTowers, placedTowerCount, fruitMargin: 42f, towerMargin: 35f))
                    {
                        chosenX = cx;
                        chosenZ = cz;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    float safeDist = Random.Range(420f, 640f);
                    chosenX = Mathf.Cos(baseAngle) * safeDist;
                    chosenZ = Mathf.Sin(baseAngle) * safeDist;
                }

                placedTowers[placedTowerCount++] = new Vector3(chosenX, chosenZ, radius);

                GameObject monolith = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                monolith.name = $"GiantTower_{i}";
                monolith.transform.SetParent(worldRoot.transform);
                monolith.transform.position = new Vector3(chosenX, halfHeight, chosenZ);
                monolith.transform.localScale = new Vector3(diameter, halfHeight, diameter);
                monolith.GetComponent<Renderer>().sharedMaterial = giantTowerMat;
            }

            // Colinas
            int hillCount = 35;
            for (int i = 0; i < hillCount; i++)
            {
                GameObject hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hill.name = $"Hill_{i}";
                hill.transform.SetParent(worldRoot.transform);

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(100f, 750f);
                float x = Mathf.Cos(angle) * dist;
                float z = Mathf.Sin(angle) * dist;
                float radius = Random.Range(60f, 150f);
                float height = Random.Range(35f, 95f);

                hill.transform.position = new Vector3(x, -height * 0.3f, z);
                hill.transform.localScale = new Vector3(radius, height, radius);
                hill.GetComponent<Renderer>().sharedMaterial = hillMat;
            }

            // Árvores Low Poly
            int treeCount = 90;
            for (int i = 0; i < treeCount; i++)
            {
                GameObject tree = new GameObject($"Tree_{i}");
                tree.transform.SetParent(worldRoot.transform);

                float x = Random.Range(-450f, 450f);
                float z = Random.Range(-450f, 450f);
                if (Mathf.Abs(x) < 30f && Mathf.Abs(z) < 30f) continue;
                tree.transform.position = new Vector3(x, 0, z);

                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(tree.transform);
                trunk.transform.localPosition = new Vector3(0, 3.5f, 0);
                trunk.transform.localScale = new Vector3(0.9f, 3.5f, 0.9f);
                trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;
                Object.DestroyImmediate(trunk.GetComponent<Collider>());

                GameObject foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                foliage.name = "Foliage";
                foliage.transform.SetParent(tree.transform);
                foliage.transform.localPosition = new Vector3(0, 8.5f, 0);
                foliage.transform.localScale = new Vector3(5.5f, 5.0f, 5.5f);
                foliage.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? foliageMat1 : foliageMat2;
                Object.DestroyImmediate(foliage.GetComponent<Collider>());
            }

            // Torres Medievais (também respeitando a distância de segurança das frutas e grandes torres)
            for (int i = 0; i < medievalTowerCount; i++)
            {
                float baseAngle = (i / (float)medievalTowerCount) * Mathf.PI * 2f;
                float tx = Mathf.Cos(baseAngle) * 370f;
                float tz = Mathf.Sin(baseAngle) * 370f;

                for (int attempt = 0; attempt < 30; attempt++)
                {
                    float angle = baseAngle + Random.Range(-0.25f, 0.25f);
                    float dist = Random.Range(180f, 380f);
                    float cx = Mathf.Cos(angle) * dist;
                    float cz = Mathf.Sin(angle) * dist;

                    if (IsPositionClear(cx, cz, 6f, fruitPositions, placedTowers, placedTowerCount, fruitMargin: 35f, towerMargin: 25f))
                    {
                        tx = cx;
                        tz = cz;
                        break;
                    }
                }

                placedTowers[placedTowerCount++] = new Vector3(tx, tz, 6f);

                GameObject tower = new GameObject($"Tower_{i}");
                tower.transform.SetParent(worldRoot.transform);
                tower.transform.position = new Vector3(tx, 0, tz);

                GameObject towerBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                towerBase.name = "StoneBase";
                towerBase.transform.SetParent(tower.transform);
                towerBase.transform.localPosition = new Vector3(0, 18f, 0);
                towerBase.transform.localScale = new Vector3(9f, 18f, 9f);
                towerBase.GetComponent<Renderer>().sharedMaterial = towerStoneMat;

                GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                roof.name = "RedRoof";
                roof.transform.SetParent(tower.transform);
                roof.transform.localPosition = new Vector3(0, 39f, 0);
                roof.transform.localScale = new Vector3(10.5f, 3.5f, 10.5f);
                roof.GetComponent<Renderer>().sharedMaterial = towerRoofMat;
            }

            return worldRoot;
        }

        private struct FoodItemDef
        {
            public string name;
            public string modelPath;
            public float scale;
            public Color beamColor;
            public Color fallbackColor;

            public FoodItemDef(string name, string modelPath, float scale, Color beamColor, Color fallbackColor)
            {
                this.name = name;
                this.modelPath = modelPath;
                this.scale = scale;
                this.beamColor = beamColor;
                this.fallbackColor = fallbackColor;
            }
        }

        private static void SetupCollectibleApples(GameObject world)
        {
            // Textura da paleta do FoodPack com filtragem Point para manter cores limpas e sem borrão
            Texture2D foodTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/FoodPack/FoodPack_Palette.png");
            Material foodMat = CreateSafeMaterial(Color.white);
            if (foodTex != null)
            {
                foodTex.filterMode = FilterMode.Point;
                foodTex.wrapMode = TextureWrapMode.Clamp;
                foodMat.mainTexture = foodTex;
                if (foodMat.HasProperty("_MainTex")) foodMat.SetTexture("_MainTex", foodTex);
                if (foodMat.HasProperty("_BaseMap")) foodMat.SetTexture("_BaseMap", foodTex);
                if (foodMat.HasProperty("_Color")) foodMat.SetColor("_Color", Color.white);
                if (foodMat.HasProperty("_BaseColor")) foodMat.SetColor("_BaseColor", Color.white);
            }

            // Definições variadas de comidas do pacote FoodPack
            FoodItemDef[] foodTypes = new FoodItemDef[]
            {
                new FoodItemDef("Apple", "Assets/Models/FoodPack/Apple.obj", 3.8f, new Color(1f, 0.25f, 0.25f, 0.40f), new Color(0.95f, 0.15f, 0.15f)),
                new FoodItemDef("Banana", "Assets/Models/FoodPack/Banana.obj", 2.2f, new Color(1f, 0.95f, 0.20f, 0.40f), new Color(1.0f, 0.88f, 0.10f)),
                new FoodItemDef("Orange", "Assets/Models/FoodPack/Orange.obj", 4.5f, new Color(1f, 0.55f, 0.15f, 0.40f), new Color(1.0f, 0.50f, 0.05f)),
                new FoodItemDef("Lemon", "Assets/Models/FoodPack/Lemon.obj", 4.2f, new Color(0.85f, 1f, 0.20f, 0.40f), new Color(0.90f, 0.95f, 0.10f)),
                new FoodItemDef("Pear", "Assets/Models/FoodPack/Pear.obj", 3.0f, new Color(0.40f, 0.95f, 0.35f, 0.40f), new Color(0.55f, 0.85f, 0.20f)),
                new FoodItemDef("Watermelon", "Assets/Models/FoodPack/Watermelon.obj", 3.6f, new Color(1f, 0.30f, 0.55f, 0.40f), new Color(0.95f, 0.20f, 0.40f)),
                new FoodItemDef("Pumpkin", "Assets/Models/FoodPack/Pumpkin.obj", 3.2f, new Color(1f, 0.45f, 0.10f, 0.40f), new Color(0.95f, 0.45f, 0.10f))
            };

            int totalFoodCount = TOTAL_FOOD_COUNT;
            for (int i = 0; i < totalFoodCount; i++)
            {
                FoodItemDef def = foodTypes[i % foodTypes.Length];
                GameObject foodGroup = new GameObject($"{def.name}_{i}");
                foodGroup.transform.SetParent(world.transform);

                Vector2 posXZ = GetFruitPositionXZ(i, totalFoodCount);
                float x = posXZ.x;
                float z = posXZ.y;
                float y = Random.Range(20f, 40f);

                foodGroup.transform.position = new Vector3(x, y, z);

                // Colisor generoso de 12 metros de raio para captura confortável
                SphereCollider groupCol = foodGroup.AddComponent<SphereCollider>();
                groupCol.isTrigger = true;
                groupCol.radius = 12.0f;

                // Rigidbody cinemático
                Rigidbody groupRb = foodGroup.AddComponent<Rigidbody>();
                groupRb.isKinematic = true;
                groupRb.useGravity = false;

                // 1. Visual da Comida (Tenta carregar mesh do modelo .obj exportado ou usa fallback)
                Mesh targetMesh = null;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(def.modelPath);
                if (prefab != null)
                {
                    MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>();
                    if (mf != null) targetMesh = mf.sharedMesh;
                }

                if (targetMesh == null)
                {
                    foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(def.modelPath))
                    {
                        if (asset is Mesh m)
                        {
                            targetMesh = m;
                            break;
                        }
                    }
                }

                if (targetMesh != null)
                {
                    GameObject visual = new GameObject("FoodVisual");
                    visual.transform.SetParent(foodGroup.transform);
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;
                    visual.transform.localScale = Vector3.one * def.scale;

                    MeshFilter mf = visual.AddComponent<MeshFilter>();
                    mf.sharedMesh = targetMesh;
                    MeshRenderer mr = visual.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = foodMat;
                }
                else
                {
                    // Fallback processual com cor temática para nunca ficar invisível
                    GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    fallback.name = "FoodVisual";
                    fallback.transform.SetParent(foodGroup.transform);
                    fallback.transform.localPosition = Vector3.zero;
                    fallback.transform.localScale = Vector3.one * 7.5f;
                    fallback.GetComponent<Renderer>().sharedMaterial = CreateSafeMaterial(def.fallbackColor);
                    Object.DestroyImmediate(fallback.GetComponent<Collider>());
                }

                // 2. Feixe de Luz Vertical Alto com cor combinando com o alimento
                Material beamMat = CreateSafeMaterial(def.beamColor, isUnlit: true);
                GameObject lightBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                lightBeam.name = "LightBeam";
                lightBeam.transform.SetParent(foodGroup.transform);
                lightBeam.transform.localPosition = new Vector3(0, 85f, 0);
                lightBeam.transform.localScale = new Vector3(2.0f, 85f, 2.0f);
                lightBeam.GetComponent<Renderer>().sharedMaterial = beamMat;
                Object.DestroyImmediate(lightBeam.GetComponent<Collider>());

                foodGroup.AddComponent<CollectibleApple>();
            }

            GameScoreManager gsm = Object.FindAnyObjectByType<GameScoreManager>();
            if (gsm != null) gsm.totalApples = totalFoodCount;
        }

        private static GameObject CreateSkyPeckBird(Vector3 spawnPosition)
        {
            GameObject oldBird = GameObject.Find("SkyPeckBird");
            if (oldBird != null) Object.DestroyImmediate(oldBird);
            GameObject oldBird2 = GameObject.Find("PlayerBird");
            if (oldBird2 != null) Object.DestroyImmediate(oldBird2);

            GameObject bird = new GameObject("SkyPeckBird");
            bird.tag = "Player";
            bird.transform.position = spawnPosition;
            Undo.RegisterCreatedObjectUndo(bird, "Create SkyPeckBird");

            // Colisor do pássaro ampliado para cobrir envergadura das asas
            SphereCollider col = bird.AddComponent<SphereCollider>();
            col.radius = 3.5f;

            // Rigidbody Cinemático (essencial na Unity para acionar eventos OnTriggerEnter confiavelmente)
            Rigidbody rb = bird.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            BirdFlightController flightController = bird.AddComponent<BirdFlightController>();

            Material birdBodyMat = CreateSafeMaterial(new Color(0.18f, 0.75f, 0.40f)); // Verde Esmeralda SkyPeck
            Material birdWingMat = CreateSafeMaterial(new Color(0.10f, 0.82f, 0.75f)); // Ciano/Verde Água
            Material wingTipMat = CreateSafeMaterial(new Color(0.0f, 0.90f, 1.0f));    // Ciano brilhante para trilhas
            Material beakMat = CreateSafeMaterial(new Color(0.98f, 0.58f, 0.08f));     // Laranja

            // 1. Tenta carregar o modelo Origami Bird
            GameObject origamiBodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/OrigamiBird/Origami_Body.obj");
            GameObject origamiLeftWingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/OrigamiBird/Origami_LeftWing.obj");
            GameObject origamiRightWingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/OrigamiBird/Origami_RightWing.obj");

            if (origamiBodyPrefab != null && origamiLeftWingPrefab != null && origamiRightWingPrefab != null)
            {
                float origamiScale = 2.4f;

                // Corpo do Origami
                GameObject bodyInstance = Object.Instantiate(origamiBodyPrefab, bird.transform);
                bodyInstance.name = "OrigamiBody";
                bodyInstance.transform.localPosition = Vector3.zero;
                bodyInstance.transform.localRotation = Quaternion.identity;
                bodyInstance.transform.localScale = Vector3.one * origamiScale;
                foreach (var c in bodyInstance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var r in bodyInstance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = birdBodyMat;

                // Asa Esquerda Articulada (pivô em -0.24, 0.67, -0.19)
                Vector3 leftPivotPos = new Vector3(-0.24f * origamiScale, 0.67f * origamiScale, -0.19f * origamiScale);
                GameObject leftWingPivot = new GameObject("LeftWingPivot");
                leftWingPivot.transform.SetParent(bird.transform);
                leftWingPivot.transform.localPosition = leftPivotPos;
                leftWingPivot.transform.localRotation = Quaternion.identity;

                GameObject leftWingInstance = Object.Instantiate(origamiLeftWingPrefab, leftWingPivot.transform);
                leftWingInstance.name = "OrigamiLeftWing";
                leftWingInstance.transform.localPosition = Vector3.zero;
                leftWingInstance.transform.localRotation = Quaternion.identity;
                leftWingInstance.transform.localScale = Vector3.one * origamiScale;
                foreach (var c in leftWingInstance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var r in leftWingInstance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = birdWingMat;

                // Ponta da asa esquerda para a trilha de vento
                GameObject leftTip = new GameObject("WingTip");
                leftTip.transform.SetParent(leftWingPivot.transform);
                leftTip.transform.localPosition = new Vector3(-1.18f * origamiScale, 0.23f * origamiScale, 0.09f * origamiScale);
                TrailRenderer leftTrail = leftTip.AddComponent<TrailRenderer>();
                SetupTrail(leftTrail, wingTipMat);

                // Asa Direita Articulada (pivô em +0.24, 0.67, -0.19)
                Vector3 rightPivotPos = new Vector3(0.24f * origamiScale, 0.67f * origamiScale, -0.19f * origamiScale);
                GameObject rightWingPivot = new GameObject("RightWingPivot");
                rightWingPivot.transform.SetParent(bird.transform);
                rightWingPivot.transform.localPosition = rightPivotPos;
                rightWingPivot.transform.localRotation = Quaternion.identity;

                GameObject rightWingInstance = Object.Instantiate(origamiRightWingPrefab, rightWingPivot.transform);
                rightWingInstance.name = "OrigamiRightWing";
                rightWingInstance.transform.localPosition = Vector3.zero;
                rightWingInstance.transform.localRotation = Quaternion.identity;
                rightWingInstance.transform.localScale = Vector3.one * origamiScale;
                foreach (var c in rightWingInstance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var r in rightWingInstance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = birdWingMat;

                // Ponta da asa direita para a trilha de vento
                GameObject rightTip = new GameObject("WingTip");
                rightTip.transform.SetParent(rightWingPivot.transform);
                rightTip.transform.localPosition = new Vector3(1.18f * origamiScale, 0.23f * origamiScale, 0.09f * origamiScale);
                TrailRenderer rightTrail = rightTip.AddComponent<TrailRenderer>();
                SetupTrail(rightTrail, wingTipMat);

                flightController.leftWing = leftWingPivot.transform;
                flightController.rightWing = rightWingPivot.transform;
                flightController.leftWingTrail = leftTrail;
                flightController.rightWingTrail = rightTrail;
            }
            else
            {
                // 2. Tenta carregar o modelo 3D alternativo (Stork)
                GameObject bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Bird_Body.obj");
                GameObject leftWingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Bird_LeftWing.obj");
                GameObject rightWingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Bird_RightWing.obj");

                float modelScale = 0.038f;

                if (bodyPrefab != null && leftWingPrefab != null && rightWingPrefab != null)
                {
                    GameObject bodyInstance = Object.Instantiate(bodyPrefab, bird.transform);
                    bodyInstance.name = "BirdBodyMesh";
                    bodyInstance.transform.localPosition = Vector3.zero;
                    bodyInstance.transform.localRotation = Quaternion.identity;
                    bodyInstance.transform.localScale = Vector3.one * modelScale;
                    foreach (var r in bodyInstance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = birdBodyMat;
                    foreach (var c in bodyInstance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

                    Vector3 leftShoulderPos = new Vector3(-8.0f * modelScale, 5.0f * modelScale, -8.0f * modelScale);
                    GameObject leftWingPivot = new GameObject("LeftWingPivot");
                    leftWingPivot.transform.SetParent(bird.transform);
                    leftWingPivot.transform.localPosition = leftShoulderPos;
                    leftWingPivot.transform.localRotation = Quaternion.identity;

                    GameObject leftWingInstance = Object.Instantiate(leftWingPrefab, leftWingPivot.transform);
                    leftWingInstance.name = "LeftWingMesh";
                    leftWingInstance.transform.localPosition = Vector3.zero;
                    leftWingInstance.transform.localRotation = Quaternion.identity;
                    leftWingInstance.transform.localScale = Vector3.one * modelScale;
                    foreach (var r in leftWingInstance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = birdWingMat;
                    foreach (var c in leftWingInstance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

                    GameObject leftTip = new GameObject("WingTip");
                    leftTip.transform.SetParent(leftWingPivot.transform);
                    leftTip.transform.localPosition = new Vector3(-88.0f * modelScale, 2.0f * modelScale, 5.0f * modelScale);
                    TrailRenderer leftTrail = leftTip.AddComponent<TrailRenderer>();
                    SetupTrail(leftTrail, wingTipMat);

                    Vector3 rightShoulderPos = new Vector3(8.0f * modelScale, 5.0f * modelScale, -8.0f * modelScale);
                    GameObject rightWingPivot = new GameObject("RightWingPivot");
                    rightWingPivot.transform.SetParent(bird.transform);
                    rightWingPivot.transform.localPosition = rightShoulderPos;
                    rightWingPivot.transform.localRotation = Quaternion.identity;

                    GameObject rightWingInstance = Object.Instantiate(rightWingPrefab, rightWingPivot.transform);
                    rightWingInstance.name = "RightWingMesh";
                    rightWingInstance.transform.localPosition = Vector3.zero;
                    rightWingInstance.transform.localRotation = Quaternion.identity;
                    rightWingInstance.transform.localScale = Vector3.one * modelScale;
                    foreach (var r in rightWingInstance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = birdWingMat;
                    foreach (var c in rightWingInstance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

                    GameObject rightTip = new GameObject("WingTip");
                    rightTip.transform.SetParent(rightWingPivot.transform);
                    rightTip.transform.localPosition = new Vector3(88.0f * modelScale, 2.0f * modelScale, 5.0f * modelScale);
                    TrailRenderer rightTrail = rightTip.AddComponent<TrailRenderer>();
                    SetupTrail(rightTrail, wingTipMat);

                    flightController.leftWing = leftWingPivot.transform;
                    flightController.rightWing = rightWingPivot.transform;
                    flightController.leftWingTrail = leftTrail;
                    flightController.rightWingTrail = rightTrail;
                }
                else
                {
                    // Fallback para primitivas procedurais caso nenhum arquivo OBJ esteja carregado
                    GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    body.name = "Body";
                    body.transform.SetParent(bird.transform);
                    body.transform.localPosition = Vector3.zero;
                    body.transform.localScale = new Vector3(1.3f, 1.1f, 1.8f);
                    body.GetComponent<Renderer>().sharedMaterial = birdBodyMat;
                    Object.DestroyImmediate(body.GetComponent<Collider>());

                    GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    head.name = "Head";
                    head.transform.SetParent(bird.transform);
                    head.transform.localPosition = new Vector3(0, 0.45f, 0.9f);
                    head.transform.localScale = new Vector3(0.9f, 0.85f, 0.95f);
                    head.GetComponent<Renderer>().sharedMaterial = birdBodyMat;
                    Object.DestroyImmediate(head.GetComponent<Collider>());

                    GameObject beak = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    beak.name = "Beak";
                    beak.transform.SetParent(head.transform);
                    beak.transform.localPosition = new Vector3(0, -0.05f, 0.65f);
                    beak.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    beak.transform.localScale = new Vector3(0.28f, 0.4f, 0.28f);
                    beak.GetComponent<Renderer>().sharedMaterial = beakMat;
                    Object.DestroyImmediate(beak.GetComponent<Collider>());

                    GameObject leftWingPivot = new GameObject("LeftWingPivot");
                    leftWingPivot.transform.SetParent(bird.transform);
                    leftWingPivot.transform.localPosition = new Vector3(-0.55f, 0.15f, 0.1f);

                    GameObject leftWingMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leftWingMesh.name = "WingMesh";
                    leftWingMesh.transform.SetParent(leftWingPivot.transform);
                    leftWingMesh.transform.localPosition = new Vector3(-1.6f, 0, -0.1f);
                    leftWingMesh.transform.localRotation = Quaternion.Euler(0, -12f, 0);
                    leftWingMesh.transform.localScale = new Vector3(3.2f, 0.08f, 1.2f);
                    leftWingMesh.GetComponent<Renderer>().sharedMaterial = wingTipMat;
                    Object.DestroyImmediate(leftWingMesh.GetComponent<Collider>());

                    GameObject leftTip = new GameObject("WingTip");
                    leftTip.transform.SetParent(leftWingPivot.transform);
                    leftTip.transform.localPosition = new Vector3(-3.2f, 0, -0.2f);
                    TrailRenderer leftTrail = leftTip.AddComponent<TrailRenderer>();
                    SetupTrail(leftTrail, wingTipMat);

                    GameObject rightWingPivot = new GameObject("RightWingPivot");
                    rightWingPivot.transform.SetParent(bird.transform);
                    rightWingPivot.transform.localPosition = new Vector3(0.55f, 0.15f, 0.1f);

                    GameObject rightWingMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rightWingMesh.name = "WingMesh";
                    rightWingMesh.transform.SetParent(rightWingPivot.transform);
                    rightWingMesh.transform.localPosition = new Vector3(1.6f, 0, -0.1f);
                    rightWingMesh.transform.localRotation = Quaternion.Euler(0, 12f, 0);
                    rightWingMesh.transform.localScale = new Vector3(3.2f, 0.08f, 1.2f);
                    rightWingMesh.GetComponent<Renderer>().sharedMaterial = wingTipMat;
                    Object.DestroyImmediate(rightWingMesh.GetComponent<Collider>());

                    GameObject rightTip = new GameObject("WingTip");
                    rightTip.transform.SetParent(rightWingPivot.transform);
                    rightTip.transform.localPosition = new Vector3(3.2f, 0, -0.2f);
                    TrailRenderer rightTrail = rightTip.AddComponent<TrailRenderer>();
                    SetupTrail(rightTrail, wingTipMat);

                    flightController.leftWing = leftWingPivot.transform;
                    flightController.rightWing = rightWingPivot.transform;
                    flightController.leftWingTrail = leftTrail;
                    flightController.rightWingTrail = rightTrail;
                }
            }

            return bird;
        }

        private static void SetupTrail(TrailRenderer trail, Material mat)
        {
            trail.sharedMaterial = mat;
            trail.time = 0.5f;
            trail.startWidth = 0.22f;
            trail.endWidth = 0.01f;
            trail.minVertexDistance = 0.15f;
            trail.autodestruct = false;
        }

        private static void SetupFollowCamera(GameObject bird)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                mainCam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
                camGo.AddComponent<AudioListener>();
            }

            SmoothFollowCamera followCam = mainCam.GetComponent<SmoothFollowCamera>();
            if (followCam == null)
            {
                followCam = mainCam.gameObject.AddComponent<SmoothFollowCamera>();
            }

            followCam.target = bird.transform;
            followCam.distance = 6.2f;
            followCam.height = 2.4f;
            followCam.positionDamping = 6.0f;
            followCam.rotationDamping = 4.5f;
        }

        private static void SetupVisionAndUI(GameObject bird)
        {
            GameObject visionGo = GameObject.Find("VisionAndHUD_Manager");
            if (visionGo != null) Object.DestroyImmediate(visionGo);

            visionGo = new GameObject("VisionAndHUD_Manager");
            Undo.RegisterCreatedObjectUndo(visionGo, "Create Vision Manager");

            BirdWebcamController webcamCtrl = visionGo.AddComponent<BirdWebcamController>();
            webcamCtrl.flightController = bird.GetComponent<BirdFlightController>();
            webcamCtrl.flapVelocityThreshold = 0.18f;
            webcamCtrl.flapCooldown = 0.22f;
            webcamCtrl.diveChestDistanceThreshold = 0.85f;

            HUDController hudCtrl = visionGo.AddComponent<HUDController>();
            hudCtrl.flightController = bird.GetComponent<BirdFlightController>();
            hudCtrl.webcamController = webcamCtrl;

            // Canvas de Interface
            GameObject canvasGo = new GameObject("SkyPeck_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.transform.SetParent(visionGo.transform);

            // Container da Webcam: Posicionado no CANTO INFERIOR DIREITO
            GameObject camContainer = new GameObject("Webcam_PiP_BottomRight");
            camContainer.transform.SetParent(canvasGo.transform);
            RectTransform camRect = camContainer.AddComponent<RectTransform>();
            camRect.anchorMin = new Vector2(1f, 0f);
            camRect.anchorMax = new Vector2(1f, 0f);
            camRect.pivot = new Vector2(1f, 0f);
            camRect.anchoredPosition = new Vector2(-25, 25);
            camRect.sizeDelta = new Vector2(280, 210);

            // RawImage da Webcam
            RawImage rawImage = camContainer.AddComponent<RawImage>();
            rawImage.color = Color.white;

            webcamCtrl.previewRawImage = rawImage;
            hudCtrl.webcamContainer = camContainer;
        }
    }
}
#endif
