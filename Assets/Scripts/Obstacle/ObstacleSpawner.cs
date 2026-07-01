using System.Collections.Generic;
using UnityEngine;
using InfiniteRunner.Core;
using InfiniteRunner.Difficulty;


namespace InfiniteRunner.Obstacle
{
    /// <summary>
    /// Tipos de obstáculo disponíveis:
    ///   Ground – cubo preto no chão  (pular ou trocar de faixa).
    ///   Tall   – cubo vermelho suspenso com vão embaixo (rolar ou trocar de faixa).
    ///   Wall   – parede branca alta  (APENAS trocar de faixa).
    /// </summary>
    public enum ObstacleType
    {
        Ground,
        Tall,
        Wall
    }

    /// <summary>
    /// Spawna obstáculos em intervalos regulares em uma das 3 faixas.
    /// A faixa é escolhida aleatoriamente mas nunca se repete duas vezes seguidas.
    /// O tipo de obstáculo também é escolhido aleatoriamente entre Ground e Tall.
    /// </summary>
    public class ObstacleSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [Tooltip("Intervalo em segundos entre cada spawn de obstáculo.")]
        [SerializeField] private float spawnInterval = 3.0f;

        [Tooltip("Atraso inicial em segundos antes do primeiro obstáculo aparecer.")]
        [SerializeField] private float initialDelay = 2.0f;

        [Tooltip("Distância Z à frente do jogador onde os obstáculos aparecem.")]
        [SerializeField] private float spawnDistance = 40.0f;

        [Tooltip("Velocidade com que os obstáculos se movem em direção ao jogador (deve coincidir com a velocidade da pista).")]
        [SerializeField] private float obstacleSpeed = 15.0f;

        [Header("Obstacle Appearance")]
        [Tooltip("Tamanho do cubo de obstáculo Ground e Wall (largura x altura x profundidade).")]
        [SerializeField] private Vector3 obstacleSize = new Vector3(1.5f, 1.5f, 1.5f);

        [Tooltip("Tamanho do obstáculo Tall. Altura maior para ser visualmente imponente enquanto o vão embaixo ainda permite rolamento.")]
        [SerializeField] private Vector3 tallObstacleSize = new Vector3(1.5f, 2.0f, 1.5f);

        [Header("Tall Obstacle Settings")]
        [Tooltip("Altura do vão livre embaixo do obstáculo suspenso (em metros). " +
                 "O jogador em pé (1.8 m) colidirá; ao rolar (0.9 m) passará por baixo.")]
        [SerializeField] private float tallGapHeight = 1.0f;

        [Tooltip("Probabilidade (0–1) de um obstáculo suspenso ser gerado.")]
        [Range(0f, 1f)]
        [SerializeField] private float tallObstacleChance = 0.35f;

        [Header("Wall Obstacle Settings")]
        [Tooltip("Altura da parede branca (em metros). Deve ser MAIOR que pulo máximo do jogador " +
                 "(jumpHeight 2.5 m + altura do jogador 1.8 m = 4.3 m). Padrão: 5.0 m.")]
        [SerializeField] private float wallHeight = 5.0f;

        [Tooltip("Probabilidade (0–1) de uma parede ser gerada em vez do cubo terrestre.")]
        [Range(0f, 1f)]
        [SerializeField] private float wallObstacleChance = 0.25f;

        [Header("Lane Settings")]
        [Tooltip("Distância lateral entre faixas (deve coincidir com PlayerController.laneDistance).")]
        [SerializeField] private float laneDistance = 3.0f;

        [Header("Double Lane Settings")]
        [Tooltip("Limiar de velocidade a partir do qual obstáculos em duas faixas começam a ser gerados.")]
        [SerializeField] private float doubleLaneSpeedThreshold = 22.5f;

        [Tooltip("Probabilidade (0-1) de gerar obstáculos em duas faixas quando a velocidade for média/alta.")]
        [Range(0f, 1f)]
        [SerializeField] private float doubleLaneChance = 0.5f;

        [Header("3D Models (Prefabs)")]
        [Tooltip("Prefab do obstáculo terrestre (Ground)")]
        [SerializeField] private GameObject groundPrefab;
        [Tooltip("Ajuste fino da posição do modelo 3D do Ground")]
        [SerializeField] private Vector3 groundVisualOffset = new Vector3(0f, 1.3f, 0f);

        [Tooltip("Prefab do obstáculo suspenso (Tall)")]
        [SerializeField] private GameObject tallPrefab;
        [Tooltip("Ajuste fino da posição do modelo 3D do Tall")]
        [SerializeField] private Vector3 tallVisualOffset = new Vector3(0f, -1.1f, 0f); // Restaura a posição que o usuário gostou

        [Tooltip("Prefab do obstáculo de parede (Wall)")]
        [SerializeField] private GameObject wallPrefab;
        [Tooltip("Ajuste fino da posição do modelo 3D do Wall")]
        [SerializeField] private Vector3 wallVisualOffset = new Vector3(0f, -0.5f, 0f); // Abaixa a parede (metade de wallHeight 5.0)

        [Header("Texture Assets")]
        [Tooltip("Material com textura para o obstáculo terrestre (Construction Barricad). Se nulo, usa cor sólida preta.")]
        [SerializeField] private Material groundMaterialAsset;

        [Tooltip("Material com textura para o obstáculo suspenso (Construction Barrier). Se nulo, usa cor sólida vermelha.")]
        [SerializeField] private Material tallMaterialAsset;

        [Tooltip("Material com textura para a parede (Red Cage Stand). Se nulo, usa cor sólida branca.")]
        [SerializeField] private Material wallMaterialAsset;

        private float spawnTimer;
        private float delayTimer;
        private bool delayElapsed;
        private int lastLane = -1; // -1 = sem faixa anterior
        private int lastFreeLane = -1; // -1 = sem faixa livre anterior

        // Referências dos obstáculos spawnados para limpeza no restart
        private List<GameObject> spawnedObstacles = new List<GameObject>();

        // Materiais criados uma vez em runtime
        private Material groundObstacleMaterial;  // Preto         – obstáculo terrestre
        private Material tallObstacleMaterial;    // Vermelho escuro – obstáculo suspenso
        private Material wallObstacleMaterial;    // Branco          – parede intransponível

        private void Start()
        {
            ResetTimers();

            // Fallback: material preto para o obstáculo terrestre (se não houver asset assignado)
            groundObstacleMaterial = new Material(Shader.Find("Standard"));
            groundObstacleMaterial.color = Color.black;
            if (groundObstacleMaterial.HasProperty("_Glossiness")) groundObstacleMaterial.SetFloat("_Glossiness", 0.0f);
            if (groundObstacleMaterial.HasProperty("_Metallic"))   groundObstacleMaterial.SetFloat("_Metallic",   0.0f);

            // Fallback: material vermelho-escuro para o obstáculo suspenso
            tallObstacleMaterial = new Material(Shader.Find("Standard"));
            tallObstacleMaterial.color = new Color(0.6f, 0.05f, 0.05f);
            if (tallObstacleMaterial.HasProperty("_Glossiness")) tallObstacleMaterial.SetFloat("_Glossiness", 0.1f);
            if (tallObstacleMaterial.HasProperty("_Metallic"))   tallObstacleMaterial.SetFloat("_Metallic",   0.0f);

            // Fallback: material branco para a parede
            wallObstacleMaterial = new Material(Shader.Find("Standard"));
            wallObstacleMaterial.color = Color.white;
            if (wallObstacleMaterial.HasProperty("_Glossiness")) wallObstacleMaterial.SetFloat("_Glossiness", 0.2f);
            if (wallObstacleMaterial.HasProperty("_Metallic"))   wallObstacleMaterial.SetFloat("_Metallic",   0.0f);

            // Inscreve no evento de restart
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameRestarted += ClearAllObstacles;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameRestarted -= ClearAllObstacles;
            }

            if (groundObstacleMaterial != null) Destroy(groundObstacleMaterial);
            if (tallObstacleMaterial   != null) Destroy(tallObstacleMaterial);
            if (wallObstacleMaterial   != null) Destroy(wallObstacleMaterial);
        }

        private void Update()
        {
            // Só spawna enquanto o jogo está rodando
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Running)
                return;

            // Aguarda o atraso inicial antes de começar a spawnar
            if (!delayElapsed)
            {
                delayTimer -= Time.deltaTime;
                if (delayTimer <= 0f)
                {
                    delayElapsed = true;
                    
                    float interval = spawnInterval;
                    if (DifficultyManager.Instance != null && DifficultyManager.Instance.CurrentSpeed > 0f)
                    {
                        interval = DifficultyManager.Instance.CurrentSpawnDistance / DifficultyManager.Instance.CurrentSpeed;
                    }
                    spawnTimer = interval;
                }
                return;
            }

            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnObstacle();
                
                float interval = spawnInterval;
                if (DifficultyManager.Instance != null && DifficultyManager.Instance.CurrentSpeed > 0f)
                {
                    interval = DifficultyManager.Instance.CurrentSpawnDistance / DifficultyManager.Instance.CurrentSpeed;
                }
                spawnTimer = interval;
            }
        }

        /// <summary>
        /// Escolhe aleatoriamente o tipo e a faixa do obstáculo e o cria.
        /// Se a velocidade estiver acima do limite médio configurado, há uma chance
        /// de gerar obstáculos em duas faixas simultaneamente.
        /// </summary>
        private void SpawnObstacle()
        {
            float currentSpeed = obstacleSpeed;
            if (DifficultyManager.Instance != null)
            {
                currentSpeed = DifficultyManager.Instance.CurrentSpeed;
            }

            // Nova mecânica: Se a velocidade for média/alta e o sorteio permitir, spawna em 2 faixas
            if (currentSpeed >= doubleLaneSpeedThreshold && Random.value < doubleLaneChance)
            {
                SpawnDoubleLaneObstacles();
            }
            else
            {
                SpawnSingleLaneObstacle();
            }

            CleanNullReferences();
        }

        /// <summary>
        /// Cria um obstáculo em uma única faixa selecionada aleatoriamente.
        /// </summary>
        private void SpawnSingleLaneObstacle()
        {
            // Reseta lastFreeLane para que na próxima vez qualquer faixa possa ser livre
            lastFreeLane = -1;

            ObstacleType type = GetRandomObstacleType();
            int lane = PickRandomLane();
            float xPos = (lane - 1) * laneDistance;

            SpawnObstacleOfType(type, xPos);
        }

        /// <summary>
        /// Cria obstáculos em duas faixas diferentes, mantendo exatamente uma faixa livre.
        /// </summary>
        private void SpawnDoubleLaneObstacles()
        {
            // Reseta lastLane para não interferir na lógica futura de faixa única
            lastLane = -1;

            // Determina a faixa livre (freeLane) garantindo que seja diferente de lastFreeLane se possível
            int freeLane;
            if (lastFreeLane < 0)
            {
                freeLane = Random.Range(0, 3);
            }
            else
            {
                // Escolhe entre as duas faixas que não eram livres
                freeLane = Random.Range(0, 2);
                if (freeLane >= lastFreeLane) freeLane++;
            }
            lastFreeLane = freeLane;

            // As faixas ocupadas serão as outras duas faixas
            for (int lane = 0; lane < 3; lane++)
            {
                if (lane == freeLane) continue;

                // Tipo de obstáculo independente para cada uma das faixas ocupadas
                ObstacleType type = GetRandomObstacleType();
                float xPos = (lane - 1) * laneDistance;
                SpawnObstacleOfType(type, xPos);
            }
        }

        /// <summary>
        /// Sorteia um tipo de obstáculo baseado nas probabilidades configuradas.
        /// </summary>
        private ObstacleType GetRandomObstacleType()
        {
            float roll = Random.value;
            if (roll < wallObstacleChance)
                return ObstacleType.Wall;
            else if (roll < wallObstacleChance + tallObstacleChance)
                return ObstacleType.Tall;
            else
                return ObstacleType.Ground;
        }

        /// <summary>
        /// Spawna um obstáculo de um tipo específico em uma determinada posição lateral.
        /// </summary>
        private void SpawnObstacleOfType(ObstacleType type, float xPos)
        {
            switch (type)
            {
                case ObstacleType.Ground: SpawnGroundObstacle(xPos); break;
                case ObstacleType.Tall:   SpawnTallObstacle(xPos);   break;
                case ObstacleType.Wall:   SpawnWallObstacle(xPos);   break;
            }
        }

        /// <summary>
        /// Cria um cubo no chão com textura de barricada de construção.
        /// O jogador precisa pular ou trocar de faixa para desviar.
        /// </summary>
        private void SpawnGroundObstacle(float xPos)
        {
            // Y = metade da altura da hitbox (assenta no chão)
            float yPos = obstacleSize.y / 2f;
            Vector3 spawnPos = new Vector3(xPos, yPos, spawnDistance);

            // Usa asset de textura se disponível, senão usa fallback de cor sólida
            Material mat = (groundMaterialAsset != null) ? groundMaterialAsset : groundObstacleMaterial;

            GameObject obstacle = CreateObstacle(
                "Obstacle_Ground",
                spawnPos,
                obstacleSize,
                mat,
                groundPrefab,
                groundVisualOffset
            );

            spawnedObstacles.Add(obstacle);
        }

        /// <summary>
        /// Cria um obstáculo suspenso com textura de barrier de construção e vão livre embaixo.
        /// Altura aumentada (tallObstacleSize.y) para maior impacto visual.
        /// O vão (tallGapHeight) é MENOR que a altura do jogador em pé (1.8 m)
        /// mas MAIOR que a altura do jogador ao rolar (0.9 m), forçando o uso
        /// de rolamento ou troca de faixa para passar.
        /// </summary>
        private void SpawnTallObstacle(float xPos)
        {
            // Y = vão + metade da altura da hitbox → a face inferior fica exatamente em tallGapHeight
            float yPos = tallGapHeight + tallObstacleSize.y / 2f;
            Vector3 spawnPos = new Vector3(xPos, yPos, spawnDistance);

            // Usa asset de textura se disponível, senão usa fallback de cor sólida
            Material mat = (tallMaterialAsset != null) ? tallMaterialAsset : tallObstacleMaterial;

            GameObject obstacle = CreateObstacle(
                "Obstacle_Tall",
                spawnPos,
                tallObstacleSize,
                mat,
                tallPrefab,
                tallVisualOffset
            );

            spawnedObstacles.Add(obstacle);
        }

        /// <summary>
        /// Cria uma parede com textura de gaiola/grade que bloqueia tanto o pulo quanto o rolamento.
        /// A única forma de desviar é trocar de faixa.
        ///
        /// Cálculo de altura mínima para bloquear o pulo:
        ///   jumpHeight (2.5 m) + altura do jogador (1.8 m) = 4.3 m → usamos 5.0 m.
        /// Rolamento também é bloqueado pois a parede começa no chão (sem vão).
        /// </summary>
        private void SpawnWallObstacle(float xPos)
        {
            // Tamanho: mesma largura/profundidade do cubo padrão, altura = wallHeight
            Vector3 wallSize = new Vector3(obstacleSize.x, wallHeight, obstacleSize.z);

            // Y = metade da altura → assenta perfeitamente no chão sem nenhum vão
            float yPos = wallHeight / 2f;
            Vector3 spawnPos = new Vector3(xPos, yPos, spawnDistance);

            // Usa asset de textura se disponível, senão usa fallback de cor sólida
            Material mat = (wallMaterialAsset != null) ? wallMaterialAsset : wallObstacleMaterial;

            GameObject obstacle = CreateObstacle(
                "Obstacle_Wall",
                spawnPos,
                wallSize,
                mat,
                wallPrefab,
                wallVisualOffset
            );

            spawnedObstacles.Add(obstacle);
        }

        /// <summary>
        /// Método auxiliar que cria o Root object, instancia o modelo 3D (ou cubo fallback),
        /// configura o BoxCollider e adiciona o ObstacleController.
        /// </summary>
        private GameObject CreateObstacle(string objName, Vector3 position, Vector3 size, Material mat, GameObject prefab, Vector3 visualOffset)
        {
            // 1. Cria o objeto raiz (lógica e colisão)
            GameObject obstacleRoot = new GameObject(objName);
            obstacleRoot.tag = "Obstacle";
            obstacleRoot.transform.position = position;

            // 2. Cria o objeto visual
            if (prefab != null)
            {
                // Instancia o modelo FBX como filho
                GameObject visual = Instantiate(prefab, obstacleRoot.transform);
                // Aplica o offset visual específico para alinhar o modelo corretamente na hitbox
                visual.transform.localPosition = visualOffset;

                // Aplica o material a todos os renderers do modelo
                if (mat != null)
                {
                    Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
                    foreach (Renderer r in renderers)
                    {
                        r.material = mat;
                    }
                }
            }
            else
            {
                // Fallback: cubo primitivo
                GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(visual.GetComponent<BoxCollider>()); // Remove o collider extra
                visual.transform.SetParent(obstacleRoot.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localScale = size;
                
                if (mat != null)
                {
                    Renderer rend = visual.GetComponent<Renderer>();
                    if (rend != null) rend.material = mat;
                }
            }

            // 3. Configura o Trigger e Hitbox na raiz
            BoxCollider col = obstacleRoot.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size; // Define o tamanho exato da hitbox independente do visual

            // 4. Script de movimento e detecção de colisão
            ObstacleController controller = obstacleRoot.AddComponent<ObstacleController>();
            float speed = obstacleSpeed;
            if (DifficultyManager.Instance != null)
            {
                speed = DifficultyManager.Instance.CurrentSpeed;
            }
            controller.moveSpeed = speed;

            return obstacleRoot;
        }

        /// <summary>
        /// Escolhe aleatoriamente uma faixa (0, 1 ou 2) diferente da última,
        /// garantindo que o jogador sempre tenha chance de desviar.
        /// </summary>
        private int PickRandomLane()
        {
            int lane;
            if (lastLane < 0)
            {
                lane = Random.Range(0, 3);
            }
            else
            {
                lane = Random.Range(0, 2);
                if (lane >= lastLane) lane++;
            }

            lastLane = lane;
            return lane;
        }

        /// <summary>
        /// Destrói todos os obstáculos ativos e reseta os timers.
        /// Chamado quando o jogo é reiniciado.
        /// </summary>
        public void ClearAllObstacles()
        {
            foreach (GameObject obs in spawnedObstacles)
            {
                if (obs != null) Destroy(obs);
            }
            spawnedObstacles.Clear();
            lastLane = -1;
            lastFreeLane = -1;
            ResetTimers();
        }

        /// <summary>
        /// Reseta os timers de atraso inicial e de spawn.
        /// </summary>
        private void ResetTimers()
        {
            delayTimer    = initialDelay;
            delayElapsed  = false;
            spawnTimer    = spawnInterval;
        }

        /// <summary>
        /// Remove referências nulas da lista (obstáculos já destruídos).
        /// </summary>
        private void CleanNullReferences()
        {
            spawnedObstacles.RemoveAll(o => o == null);
        }
    }
}
