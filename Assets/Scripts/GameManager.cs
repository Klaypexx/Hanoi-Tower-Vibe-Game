using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// Ханойские башни - главный менеджер игры.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Настройки уровней")]
    [SerializeField] private LevelLibrary levelLibrary;

    [Header("Настройки доски")]
    [SerializeField] private int columnsCount = 3;
    [SerializeField] private float columnSpacing = 4f;
    [SerializeField] private float baseY = -3.5f;
    [SerializeField] private float pieceHeight = 0.5f;
    [SerializeField] private float pieceSpacing = 0.55f;

    [Header("Цвета фишек")]
    [SerializeField] private Color[] piecePalette = {
        new Color(0.90f, 0.30f, 0.30f),  // Красный
        new Color(0.95f, 0.55f, 0.20f),  // Оранжевый
        new Color(0.95f, 0.85f, 0.25f),  // Жёлтый
        new Color(0.40f, 0.80f, 0.40f),  // Зелёный
        new Color(0.30f, 0.70f, 0.90f),  // Голубой
        new Color(0.55f, 0.45f, 0.90f),  // Фиолетовый
        new Color(0.90f, 0.45f, 0.70f),  // Розовый
        new Color(0.70f, 0.70f, 0.70f),  // Серый
    };

    // Состояние колонок
    private readonly List<Column> _columns = new();
    private readonly List<Piece> _allPieces = new();

    // UI элементы
    private Canvas _canvas;
    private GameObject _mainMenuPanel;
    private GameObject _rulesPanel;
    private GameObject _levelSelectPanel;
    private GameObject _gamePanel;
    private GameObject _winPanel;
    
    // Элементы GamePanel
    private Text _timerText;
    private Text _movesText;
    
    // Элементы WinPanel
    private Text _winMessageText;
    private Text _winTimeText;
    private Button _winNextBtn;

    // Состояние игры
    public enum GameState
    {
        Menu,
        Rules,
        LevelSelect,
        Game,
        Win
    }
    private GameState _currentState;

    private LevelConfig[] _levels;
    private int _currentLevel;
    private float _timeLeft;
    private int _moveCount;
    private bool _isPlaying;

    // Перетаскивание
    private Camera _camera;
    private Piece _draggedPiece;
    private Vector3 _dragOffset;
    private int _dragOriginalSortingOrder;

    private void Awake()
    {
        _camera = Camera.main;
        SetupCamera();
        InitializeLevels();
        CreateBoard();
        CreateUI();
        ShowMenu();
    }

    private void Update()
    {
        HandleDragging();

        if (!_isPlaying) return;

        var level = _levels[_currentLevel];
        if (level.timeLimitSeconds > 0)
        {
            _timeLeft -= Time.deltaTime;
            if (_timeLeft <= 0)
            {
                _timeLeft = 0;
                GameOver("Время вышло!");
            }
        }
        UpdateUI();
    }

    private void HandleDragging()
    {
        if (_currentState != GameState.Game) return;

        var mouse = Mouse.current;
        if (mouse == null || _camera == null) return;

        Vector2 mouseScreenPos = mouse.position.ReadValue();
        Vector3 mouseWorld = _camera.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, 10f));
        mouseWorld.z = 0;

        // Начало перетаскивания
        if (mouse.leftButton.wasPressedThisFrame && _draggedPiece == null)
        {
            Piece clickedPiece = FindPieceAtPosition(mouseWorld);
            if (clickedPiece != null && CanPickUp(clickedPiece))
            {
                _draggedPiece = clickedPiece;
                _dragOffset = clickedPiece.transform.position - mouseWorld;
                _dragOriginalSortingOrder = clickedPiece.Renderer.sortingOrder;
                clickedPiece.SetSortingOrder(100);
            }
        }

        // Перетаскивание
        if (_draggedPiece != null)
        {
            Vector3 newPos = mouseWorld + _dragOffset;
            newPos.z = 0;
            _draggedPiece.transform.position = newPos;
        }

        // Конец перетаскивания
        if (mouse.leftButton.wasReleasedThisFrame && _draggedPiece != null)
        {
            _draggedPiece.SetSortingOrder(_dragOriginalSortingOrder);
            OnPieceDropped(_draggedPiece, _draggedPiece.transform.position);
            _draggedPiece = null;
        }
    }

    private Piece FindPieceAtPosition(Vector3 worldPos)
    {
        // Сначала проверяем только верхние фишки каждой колонки (только их можно взять)
        Piece bestMatch = null;
        float highestY = float.MinValue;
        
        foreach (var col in _columns)
        {
            if (col.Pieces.Count > 0)
            {
                Piece topPiece = col.Pieces.Peek();
                if (topPiece != null && topPiece.Collider != null)
                {
                    Bounds bounds = topPiece.Collider.bounds;
                    if (bounds.Contains(worldPos))
                    {
                        if (topPiece.transform.position.y > highestY)
                        {
                            highestY = topPiece.transform.position.y;
                            bestMatch = topPiece;
                        }
                    }
                }
            }
        }
        
        if (bestMatch != null)
            return bestMatch;
        
        return null;
    }

    private void SetupCamera()
    {
        if (_camera != null)
        {
            _camera.orthographic = true;
            _camera.orthographicSize = 6f;
            _camera.backgroundColor = Color.white;
            _camera.transform.position = new Vector3(0, 0, -10);
        }
    }

    private void InitializeLevels()
    {
        if (levelLibrary != null && levelLibrary.levels != null && levelLibrary.levels.Length > 0)
        {
            _levels = levelLibrary.levels;
        }
        else
        {
            _levels = new LevelConfig[]
            {
                new() { pieceCount = 3, timeLimitSeconds = 60, moveLimit = 0 },
                new() { pieceCount = 4, timeLimitSeconds = 90, moveLimit = 0 },
                new() { pieceCount = 5, timeLimitSeconds = 120, moveLimit = 0 },
                new() { pieceCount = 6, timeLimitSeconds = 180, moveLimit = 0 },
                new() { pieceCount = 7, timeLimitSeconds = 240, moveLimit = 0 },
            };
        }
    }

    private void CreateBoard()
    {
        foreach (var col in _columns)
        {
            if (col.GameObject != null)
                Destroy(col.GameObject);
        }
        _columns.Clear();

        float totalWidth = (columnsCount - 1) * columnSpacing;
        float startX = -totalWidth / 2f;
        
        float vesselWidth = 3.5f;
        float vesselHeight = 5.5f;
        float borderThickness = 0.15f;

        for (int i = 0; i < columnsCount; i++)
        {
            float x = startX + i * columnSpacing;
            
            var vesselGo = new GameObject($"Vessel_{i}");
            vesselGo.transform.position = new Vector3(x, baseY - borderThickness, 0);
            vesselGo.transform.SetParent(transform);

            var vesselRenderer = vesselGo.AddComponent<SpriteRenderer>();
            vesselRenderer.sprite = CreateVesselSprite(vesselWidth, vesselHeight, borderThickness);
            vesselRenderer.sortingOrder = 20;

            var zoneGo = new GameObject($"DropZone_{i}");
            zoneGo.transform.position = new Vector3(x, baseY + 2f, 0);
            zoneGo.transform.SetParent(transform);
            
            var zoneCollider = zoneGo.AddComponent<BoxCollider2D>();
            zoneCollider.size = new Vector2(3.5f, 5f);
            zoneCollider.isTrigger = true;

            _columns.Add(new Column
            {
                GameObject = vesselGo,
                X = x,
                Pieces = new Stack<Piece>()
            });
        }
    }

    private Sprite CreateVesselSprite(float width, float height, float borderThickness)
    {
        int texHeight = 256;
        int texWidth = Mathf.RoundToInt(texHeight * (width / height));
        
        var tex = new Texture2D(texWidth, texHeight);
        var pixels = new Color[texWidth * texHeight];
        
        int borderPxY = Mathf.RoundToInt(texHeight * (borderThickness / height));
        int borderPxX = Mathf.RoundToInt(texWidth * (borderThickness / width));
        
        if (borderPxY < 1) borderPxY = 1;
        if (borderPxX < 1) borderPxX = 1;

        Color borderColor = new Color(0.6f, 0.6f, 0.7f, 1f); 
        Color glassColor = new Color(0.9f, 0.95f, 1f, 0.2f); 

        for (int y = 0; y < texHeight; y++)
        {
            for (int x = 0; x < texWidth; x++)
            {
                bool isBorder = false;
                if (y < borderPxY) isBorder = true;
                else if (x < borderPxX) isBorder = true;
                else if (x >= texWidth - borderPxX) isBorder = true;
                
                pixels[y * texWidth + x] = isBorder ? borderColor : glassColor;
            }
        }
        
        tex.SetPixels(pixels);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        
        float ppu = texHeight / height;
        return Sprite.Create(tex, new Rect(0, 0, texWidth, texHeight), new Vector2(0.5f, 0f), ppu);
    }

    private void CreateUI()
    {
        var canvasGo = new GameObject("GameCanvas");
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f; // Баланс между шириной и высотой

        canvasGo.AddComponent<GraphicRaycaster>();

        // 1. Main Menu Panel
        _mainMenuPanel = CreatePanel("MainMenuPanel", _canvas.transform);
        
        // Заголовок (вверху)
        var titleText = CreateText(_mainMenuPanel.transform, "Title", "HANOI TOWER", 72, new Vector2(0, 0), new Color(0.2f, 0.2f, 0.2f));
        titleText.fontStyle = FontStyle.Bold;
        var titleTextRect = titleText.rectTransform;
        titleTextRect.anchorMin = new Vector2(0.5f, 1f);
        titleTextRect.anchorMax = new Vector2(0.5f, 1f);
        titleTextRect.pivot = new Vector2(0.5f, 1f);
        titleTextRect.anchoredPosition = new Vector2(0, -150);
        
        // Подзаголовок
        var subtitleText = CreateText(_mainMenuPanel.transform, "Subtitle", "Classic Puzzle Game", 32, new Vector2(0, 0), new Color(0.5f, 0.5f, 0.5f));
        var subtitleRect = subtitleText.rectTransform;
        subtitleRect.anchorMin = new Vector2(0.5f, 1f);
        subtitleRect.anchorMax = new Vector2(0.5f, 1f);
        subtitleRect.pivot = new Vector2(0.5f, 1f);
        subtitleRect.anchoredPosition = new Vector2(0, -230);
        
        // Кнопка Play (по центру)
        var playBtn = CreateButton(_mainMenuPanel.transform, "PlayBtn", "PLAY", new Vector2(0, 100), 
            new Color(0.2f, 0.7f, 0.3f), Color.white, new Vector2(320, 80));
        var playBtnRect = playBtn.GetComponent<RectTransform>();
        playBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        playBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        playBtnRect.pivot = new Vector2(0.5f, 0.5f);
        playBtnRect.anchoredPosition = new Vector2(0, 150);
        playBtn.onClick.AddListener(ShowLevelSelect);
        
        // Кнопка Manual
        var manualBtn = CreateButton(_mainMenuPanel.transform, "ManualBtn", "MANUAL", new Vector2(0, 0), 
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.2f, 0.2f), new Vector2(320, 80));
        var manualBtnRect = manualBtn.GetComponent<RectTransform>();
        manualBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        manualBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        manualBtnRect.pivot = new Vector2(0.5f, 0.5f);
        manualBtnRect.anchoredPosition = new Vector2(0, 50);
        manualBtn.onClick.AddListener(ShowRules);
        
        // Кнопка Exit (внизу)
        var exitBtn = CreateButton(_mainMenuPanel.transform, "ExitBtn", "EXIT", new Vector2(0, -100), 
            new Color(0.9f, 0.3f, 0.3f), Color.white, new Vector2(320, 80));
        var exitBtnRect = exitBtn.GetComponent<RectTransform>();
        exitBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        exitBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        exitBtnRect.pivot = new Vector2(0.5f, 0.5f);
        exitBtnRect.anchoredPosition = new Vector2(0, -50);
        exitBtn.onClick.AddListener(() => Application.Quit());
        
        // 2. Rules Panel
        _rulesPanel = CreatePanel("RulesPanel", _canvas.transform, true);
        
        // Заголовок (вверху)
        var rulesTitle = CreateText(_rulesPanel.transform, "RulesTitle", "КАК ИГРАТЬ", 56, new Vector2(0, 0), new Color(0.2f, 0.2f, 0.2f));
        rulesTitle.fontStyle = FontStyle.Bold;
        var titleRect = rulesTitle.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0, -40);
        
        // Текст правил на русском (по центру, между заголовком и кнопками)
        string rulesText = "ЦЕЛЬ\n\nПереместите все диски с левого\nстержня на правый стержень.\n\n" +
                          "ПРАВИЛА\n\n" +
                          "1. За один раз можно переместить\n   только один диск.\n\n" +
                          "2. Каждый ход состоит в том, чтобы\nвзять верхний диск с одной стопки\nи положить его поверх\nдругой стопки.\n\n" +
                          "3. Больший диск нельзя класть\nна меньший диск.\n\n";
        
        var rulesContent = CreateText(_rulesPanel.transform, "RulesContent", rulesText, 36, new Vector2(0, 0), new Color(0.2f, 0.2f, 0.2f), TextAnchor.MiddleCenter);
        var contentRect = rulesContent.rectTransform;
        contentRect.anchorMin = new Vector2(0.5f, 0.5f);
        contentRect.anchorMax = new Vector2(0.5f, 0.5f);
        contentRect.pivot = new Vector2(0.5f, 0.5f);
        contentRect.anchoredPosition = new Vector2(0, 20);
        contentRect.sizeDelta = new Vector2(900, 900);
        rulesContent.horizontalOverflow = HorizontalWrapMode.Wrap;
        rulesContent.verticalOverflow = VerticalWrapMode.Overflow;
        
        // Кнопка Вернуться в меню (внизу)
        var rulesBackBtn = CreateButton(_rulesPanel.transform, "RulesBackBtn", "ВЕРНУТЬСЯ В МЕНЮ", new Vector2(0, 0), 
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.2f, 0.2f), new Vector2(400, 90));
        var backBtnRect = rulesBackBtn.GetComponent<RectTransform>();
        backBtnRect.anchorMin = new Vector2(0.5f, 0f);
        backBtnRect.anchorMax = new Vector2(0.5f, 0f);
        backBtnRect.pivot = new Vector2(0.5f, 0f);
        backBtnRect.anchoredPosition = new Vector2(0, 50);
        rulesBackBtn.onClick.AddListener(ShowMenu);
        
        // Кнопка Играть (выше кнопки возврата)
        var rulesPlayBtn = CreateButton(_rulesPanel.transform, "RulesPlayBtn", "ИГРАТЬ", new Vector2(0, 0), 
            new Color(0.2f, 0.7f, 0.3f), Color.white, new Vector2(400, 90));
        var rulesPlayBtnRect = rulesPlayBtn.GetComponent<RectTransform>();
        rulesPlayBtnRect.anchorMin = new Vector2(0.5f, 0f);
        rulesPlayBtnRect.anchorMax = new Vector2(0.5f, 0f);
        rulesPlayBtnRect.pivot = new Vector2(0.5f, 0f);
        rulesPlayBtnRect.anchoredPosition = new Vector2(0, 160);
        rulesPlayBtn.onClick.AddListener(ShowLevelSelect);

        // 3. Level Select Panel
        _levelSelectPanel = CreatePanel("LevelSelectPanel", _canvas.transform);
        
        // Заголовок (вверху)
        var levelTitleBg = CreateImage(_levelSelectPanel.transform, "TitleBg", new Vector2(600, 100), new Vector2(0, 0), new Color(0.2f, 0.7f, 0.3f));
        var titleBgRect = levelTitleBg.rectTransform;
        titleBgRect.anchorMin = new Vector2(0.5f, 1f);
        titleBgRect.anchorMax = new Vector2(0.5f, 1f);
        titleBgRect.pivot = new Vector2(0.5f, 1f);
        titleBgRect.anchoredPosition = new Vector2(0, -40);
        
        var levelTitle = CreateText(levelTitleBg.transform, "LevelTitle", "SELECT LEVEL", 44, Vector2.zero, Color.white);
        levelTitle.fontStyle = FontStyle.Bold;
        
        // Сетка уровней (по центру)
        var gridGo = new GameObject("LevelGrid");
        gridGo.transform.SetParent(_levelSelectPanel.transform, false);
        var gridRect = gridGo.AddComponent<RectTransform>();
        gridRect.anchorMin = new Vector2(0.5f, 0.5f);
        gridRect.anchorMax = new Vector2(0.5f, 0.5f);
        gridRect.pivot = new Vector2(0.5f, 0.5f);
        gridRect.anchoredPosition = new Vector2(0, 50);
        gridRect.sizeDelta = new Vector2(900, 700);
        var grid = gridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(180, 180);
        grid.spacing = new Vector2(30, 30);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.MiddleCenter;

        for (int i = 0; i < _levels.Length; i++)
        {
            int levelIdx = i;
            bool isUnlocked = (i == 0 || i <= GetMaxOpenLevel());
            
            var lvlBtn = CreateButton(gridGo.transform, $"Level{i}", (i + 1).ToString(), Vector2.zero, 
                isUnlocked ? new Color(0.2f, 0.7f, 0.3f) : new Color(0.7f, 0.7f, 0.7f), 
                Color.white, new Vector2(180, 180));
            
            // Настройка текста внутри кнопки уровня
            var btnText = lvlBtn.GetComponentInChildren<Text>();
            if (btnText != null)
            {
                btnText.fontSize = 48;
                btnText.fontStyle = FontStyle.Bold;
            }
            
            if (isUnlocked)
            {
                lvlBtn.onClick.AddListener(() => StartLevel(levelIdx));
            }
            else
            {
                lvlBtn.interactable = false;
            }
        }

        // Кнопка Back (внизу)
        var levelSelectBackBtn = CreateButton(_levelSelectPanel.transform, "BackBtn", "BACK TO MENU", new Vector2(0, 0), 
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.2f, 0.2f), new Vector2(320, 80));
        var levelSelectBackBtnRect = levelSelectBackBtn.GetComponent<RectTransform>();
        levelSelectBackBtnRect.anchorMin = new Vector2(0.5f, 0f);
        levelSelectBackBtnRect.anchorMax = new Vector2(0.5f, 0f);
        levelSelectBackBtnRect.pivot = new Vector2(0.5f, 0f);
        levelSelectBackBtnRect.anchoredPosition = new Vector2(0, 50);
        levelSelectBackBtn.onClick.AddListener(ShowMenu);

        // 4. Game Panel (HUD)
        _gamePanel = CreatePanel("GamePanel", _canvas.transform);
        
        // HUD контейнер вверху
        var hudContainer = new GameObject("HUDContainer");
        hudContainer.transform.SetParent(_gamePanel.transform, false);
        var hudRect = hudContainer.AddComponent<RectTransform>();
        hudRect.anchorMin = new Vector2(0f, 1f);
        hudRect.anchorMax = new Vector2(1f, 1f);
        hudRect.pivot = new Vector2(0.5f, 1f);
        hudRect.anchoredPosition = new Vector2(0, -30);
        hudRect.sizeDelta = new Vector2(0, 120);
        
        // Таймер слева
        _timerText = CreateText(hudContainer.transform, "TimerText", "Time: 00:00", 40, new Vector2(0, 0), new Color(0.2f, 0.2f, 0.2f), TextAnchor.MiddleLeft);
        var timerRect = _timerText.rectTransform;
        timerRect.anchorMin = new Vector2(0f, 0.5f);
        timerRect.anchorMax = new Vector2(0f, 0.5f);
        timerRect.pivot = new Vector2(0f, 0.5f);
        timerRect.anchoredPosition = new Vector2(40, 0);
        timerRect.sizeDelta = new Vector2(400, 60);
        _timerText.fontStyle = FontStyle.Bold;
        
        // Счетчик ходов справа
        _movesText = CreateText(hudContainer.transform, "MovesText", "Moves: 0", 40, new Vector2(0, 0), new Color(0.2f, 0.2f, 0.2f), TextAnchor.MiddleRight);
        var movesRect = _movesText.rectTransform;
        movesRect.anchorMin = new Vector2(1f, 0.5f);
        movesRect.anchorMax = new Vector2(1f, 0.5f);
        movesRect.pivot = new Vector2(1f, 0.5f);
        movesRect.anchoredPosition = new Vector2(-40, 0);
        movesRect.sizeDelta = new Vector2(400, 60);
        _movesText.fontStyle = FontStyle.Bold;
        
        // Кнопки внизу
        var gameMenuBtn = CreateButton(_gamePanel.transform, "GameMenuBtn", "MENU", new Vector2(0, 0), 
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.2f, 0.2f), new Vector2(250, 70));
        var gameMenuBtnRect = gameMenuBtn.GetComponent<RectTransform>();
        gameMenuBtnRect.anchorMin = new Vector2(0.5f, 0f);
        gameMenuBtnRect.anchorMax = new Vector2(0.5f, 0f);
        gameMenuBtnRect.pivot = new Vector2(0.5f, 0f);
        gameMenuBtnRect.anchoredPosition = new Vector2(-150, 50);
        gameMenuBtn.onClick.AddListener(ShowLevelSelect);
        
        var gameRestartBtn = CreateButton(_gamePanel.transform, "GameRestartBtn", "RESTART", new Vector2(0, 0), 
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.2f, 0.2f), new Vector2(250, 70));
        var gameRestartBtnRect = gameRestartBtn.GetComponent<RectTransform>();
        gameRestartBtnRect.anchorMin = new Vector2(0.5f, 0f);
        gameRestartBtnRect.anchorMax = new Vector2(0.5f, 0f);
        gameRestartBtnRect.pivot = new Vector2(0.5f, 0f);
        gameRestartBtnRect.anchoredPosition = new Vector2(150, 50);
        gameRestartBtn.onClick.AddListener(RestartLevel);

        // 5. Win Panel
        _winPanel = CreatePanel("WinPanel", _canvas.transform);
        
        // Заголовок победы (вверху)
        var winTitleBg = CreateImage(_winPanel.transform, "WinTitleBg", new Vector2(700, 140), new Vector2(0, 0), new Color(0.2f, 0.7f, 0.3f));
        var winTitleBgRect = winTitleBg.rectTransform;
        winTitleBgRect.anchorMin = new Vector2(0.5f, 1f);
        winTitleBgRect.anchorMax = new Vector2(0.5f, 1f);
        winTitleBgRect.pivot = new Vector2(0.5f, 1f);
        winTitleBgRect.anchoredPosition = new Vector2(0, -100);
        
        _winMessageText = CreateText(winTitleBg.transform, "WinTitle", "LEVEL COMPLETE!", 52, Vector2.zero, Color.white);
        _winMessageText.fontStyle = FontStyle.Bold;
        
        // Время прохождения (под заголовком)
        _winTimeText = CreateText(_winPanel.transform, "WinTime", "Time: 0 sec", 38, new Vector2(0, 0), new Color(0.3f, 0.3f, 0.3f));
        var winTimeRect = _winTimeText.rectTransform;
        winTimeRect.anchorMin = new Vector2(0.5f, 0.5f);
        winTimeRect.anchorMax = new Vector2(0.5f, 0.5f);
        winTimeRect.pivot = new Vector2(0.5f, 0.5f);
        winTimeRect.anchoredPosition = new Vector2(0, 100);
        _winTimeText.fontStyle = FontStyle.Normal;
        
        // Кнопка Next Level (по центру, ниже времени)
        _winNextBtn = CreateButton(_winPanel.transform, "NextLevelBtn", "NEXT LEVEL", new Vector2(0, 0), 
            new Color(1f, 0.7f, 0.2f), Color.white, new Vector2(320, 80));
        var winNextBtnRect = _winNextBtn.GetComponent<RectTransform>();
        winNextBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        winNextBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        winNextBtnRect.pivot = new Vector2(0.5f, 0.5f);
        winNextBtnRect.anchoredPosition = new Vector2(0, -50);
        _winNextBtn.onClick.AddListener(NextLevel);
        
        // Кнопка Menu (ниже кнопки Next Level)
        var menuBtn = CreateButton(_winPanel.transform, "MenuBtn", "MENU", new Vector2(0, 0), 
            new Color(0.95f, 0.95f, 0.95f), new Color(0.2f, 0.2f, 0.2f), new Vector2(320, 80));
        var menuBtnRect = menuBtn.GetComponent<RectTransform>();
        menuBtnRect.anchorMin = new Vector2(0.5f, 0.5f);
        menuBtnRect.anchorMax = new Vector2(0.5f, 0.5f);
        menuBtnRect.pivot = new Vector2(0.5f, 0.5f);
        menuBtnRect.anchoredPosition = new Vector2(0, -150);
        menuBtn.onClick.AddListener(ShowMenu);
    }

    private void ShowMenu()
    {
        _currentState = GameState.Menu;
        _mainMenuPanel.SetActive(true);
        _rulesPanel.SetActive(false);
        _levelSelectPanel.SetActive(false);
        _gamePanel.SetActive(false);
        _winPanel.SetActive(false);
        HidePieces(true);
    }

    private void ShowRules()
    {
        _currentState = GameState.Rules;
        _mainMenuPanel.SetActive(false);
        _rulesPanel.SetActive(true);
        _levelSelectPanel.SetActive(false);
        _gamePanel.SetActive(false);
        _winPanel.SetActive(false);
        HidePieces(true);
    }

    private void ShowLevelSelect()
    {
        _currentState = GameState.LevelSelect;
        _mainMenuPanel.SetActive(false);
        _rulesPanel.SetActive(false);
        _levelSelectPanel.SetActive(true);
        _gamePanel.SetActive(false);
        _winPanel.SetActive(false);
        HidePieces(true);
    }

    private void ShowGame()
    {
        _currentState = GameState.Game;
        _mainMenuPanel.SetActive(false);
        _rulesPanel.SetActive(false);
        _levelSelectPanel.SetActive(false);
        _gamePanel.SetActive(true);
        _winPanel.SetActive(false);
        HidePieces(false);
    }

    private void ShowWin()
    {
        _currentState = GameState.Win;
        _mainMenuPanel.SetActive(false);
        _rulesPanel.SetActive(false);
        _levelSelectPanel.SetActive(false);
        _gamePanel.SetActive(false);
        _winPanel.SetActive(true);
        
        // Показываем время прохождения
        var level = _levels[_currentLevel];
        float timeSpent = level.timeLimitSeconds > 0 ? (level.timeLimitSeconds - _timeLeft) : 0;
        int minutes = Mathf.FloorToInt(timeSpent / 60);
        int seconds = Mathf.CeilToInt(timeSpent % 60);
        
        if (level.timeLimitSeconds > 0)
            _winTimeText.text = $"Time: {minutes:00}:{seconds:00}";
        else
            _winTimeText.text = $"Moves: {_moveCount}";
        
        // Показываем/скрываем кнопку Next Level в зависимости от наличия следующего уровня
        if (_winNextBtn != null)
        {
            _winNextBtn.gameObject.SetActive(_currentLevel < _levels.Length - 1);
        }
    }

    private void HidePieces(bool hide)
    {
        foreach (var piece in _allPieces)
        {
            if (piece != null) piece.gameObject.SetActive(!hide);
        }
        foreach (var col in _columns)
        {
            if (col.GameObject != null) col.GameObject.SetActive(!hide);
        }
        // Rods are children of columns now? No, they are siblings in CreateBoard.
        // Actually CreateBoard parents everything to transform (GameManager).
        // Let's just toggle visibility of board elements.
        // Actually board elements should only be visible in Game.
        
        // Better: Clear board when not in game? No, better just hide.
        // I will just iterate over all children of GameManager and hide them if they start with "Column" or "Piece"
        foreach (Transform child in transform)
        {
            if (child.name.StartsWith("Column") || child.name.StartsWith("Vessel") || child.name.StartsWith("Piece") || child.name.StartsWith("DropZone"))
            {
                child.gameObject.SetActive(!hide);
            }
        }
    }

    private GameObject CreatePanel(string name, Transform parent, bool addBackground = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        
        if (addBackground)
        {
            var img = go.AddComponent<Image>();
            img.color = Color.white;
        }
        
        return go;
    }

    private Text CreateText(Transform parent, string name, string content, int fontSize, Vector2 pos, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;
        var rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(600, 100);
        
        var text = go.AddComponent<Text>();
        text.raycastTarget = false;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null) text.font = Font.CreateDynamicFontFromOSFont("Arial", fontSize);
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = FontStyle.Normal;
        
        return text;
    }

    private Image CreateImage(Transform parent, string name, Vector2 size, Vector2 pos, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one; // Явно задаем масштаб
        var rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        
        var img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private Button CreateButton(Transform parent, string name, string text, Vector2 pos, Color bgColor, Color textColor, Vector2? size = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;
        var rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size ?? new Vector2(280, 70);
        
        var img = go.AddComponent<Image>();
        img.color = bgColor;
        
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        
        // Настройка цветов кнопки для hover/pressed состояний
        var colors = btn.colors;
        colors.highlightedColor = new Color(bgColor.r * 0.9f, bgColor.g * 0.9f, bgColor.b * 0.9f);
        colors.pressedColor = new Color(bgColor.r * 0.8f, bgColor.g * 0.8f, bgColor.b * 0.8f);
        colors.selectedColor = bgColor;
        colors.disabledColor = new Color(bgColor.r * 0.5f, bgColor.g * 0.5f, bgColor.b * 0.5f);
        btn.colors = colors;
        
        CreateText(go.transform, "Text", text, 28, Vector2.zero, textColor);
        
        return btn;
    }

    private int GetMaxOpenLevel()
    {
        return 10;
    }

    private void StartLevel(int levelIndex)
    {
        _currentLevel = Mathf.Clamp(levelIndex, 0, _levels.Length - 1);
        var level = _levels[_currentLevel];

        _draggedPiece = null;

        foreach (var piece in _allPieces)
        {
            if (piece != null)
                Destroy(piece.gameObject);
        }
        _allPieces.Clear();
        
        foreach (var col in _columns)
            col.Pieces.Clear();

        _timeLeft = level.timeLimitSeconds;
        _moveCount = 0;
        _isPlaying = true;

        int count = level.pieceCount;
        for (int i = count; i >= 1; i--)
        {
            CreatePiece(i, count);
        }

        ShowGame();
        UpdateUI();
    }

    private void CreatePiece(int size, int maxSize)
    {
        float minWidth = 0.8f;
        float maxWidth = 2.5f;
        
        float t = maxSize > 1 ? (float)(size - 1) / (maxSize - 1) : 0f;
        float width = Mathf.Lerp(minWidth, maxWidth, t);

        var go = new GameObject($"Piece_{size}");
        go.transform.SetParent(transform);

        var piece = go.AddComponent<Piece>();
        piece.Initialize(size, this);

        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = CreateSprite(width, pieceHeight);
        renderer.color = new Color(0.4f, 0.8f, 0.4f);
        renderer.sortingOrder = 10 + size;

        go.transform.localScale = Vector3.one;

        var collider = go.GetComponent<BoxCollider2D>();
        collider.size = new Vector2(width, pieceHeight);

        var canvasGo = new GameObject("NumberCanvas");
        canvasGo.transform.SetParent(go.transform);
        canvasGo.transform.localPosition = Vector3.zero;
        canvasGo.transform.localScale = new Vector3(0.005f, 0.005f, 1f); // Уменьшаем масштаб канваса
        
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = _camera;
        canvas.sortingLayerName = "Default";
        canvas.sortingOrder = 100 + size;

        var rect = canvasGo.GetComponent<RectTransform>();
        // Увеличиваем размер канваса в пикселях, чтобы компенсировать малый масштаб
        // scale 0.005 -> 200 пикселей на 1 юнит
        rect.sizeDelta = new Vector2(width * 200, pieceHeight * 200);

        var textGo = new GameObject("NumberText");
        textGo.transform.SetParent(canvasGo.transform);
        textGo.transform.localPosition = Vector3.zero;
        textGo.transform.localScale = Vector3.one; // Важно! Сбрасываем масштаб текста
        
        var textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        var text = textGo.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null) text.font = Font.CreateDynamicFontFromOSFont("Arial", 50); // Увеличиваем шрифт для четкости
        text.text = size.ToString();
        text.fontSize = 80; // Шрифт стал больше, так как канвас стал "больше" в пикселях
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;

        _allPieces.Add(piece);
        PlacePieceOnColumn(piece, 0);
    }

    private Sprite CreateSprite(float width, float height)
    {
        int texWidth = Mathf.Max(8, Mathf.RoundToInt(64 * (width / height)));
        int texHeight = 64;
        
        var tex = new Texture2D(texWidth, texHeight);
        var pixels = new Color[texWidth * texHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        
        float ppu = texHeight / height;
        return Sprite.Create(tex, new Rect(0, 0, texWidth, texHeight), new Vector2(0.5f, 0.5f), ppu);
    }

    private void PlacePieceOnColumn(Piece piece, int columnIndex)
    {
        var col = _columns[columnIndex];
        col.Pieces.Push(piece);
        piece.CurrentColumn = columnIndex;

        int stackIndex = col.Pieces.Count - 1;
        float y = baseY + pieceHeight / 2f + stackIndex * pieceSpacing;
        piece.transform.position = new Vector3(col.X, y, 0);
    }

    public bool CanPickUp(Piece piece)
    {
        if (!_isPlaying || _currentState != GameState.Game) return false;

        var col = _columns[piece.CurrentColumn];
        return col.Pieces.Count > 0 && col.Pieces.Peek() == piece;
    }

    private void OnPieceDropped(Piece piece, Vector3 dropPosition)
    {
        int originCol = piece.CurrentColumn;
        int targetCol = FindNearestColumn(dropPosition.x);

        if (CanPlaceOn(piece, targetCol))
        {
            _columns[originCol].Pieces.Pop();
            
            var col = _columns[targetCol];
            col.Pieces.Push(piece);
            piece.CurrentColumn = targetCol;

            int stackIndex = col.Pieces.Count - 1;
            float y = baseY + stackIndex * pieceSpacing;
            piece.transform.position = new Vector3(col.X, y, 0);

            if (originCol != targetCol)
            {
                _moveCount++;
                CheckMoveLimit();
                CheckWin();
            }
        }
        else
        {
            var col = _columns[originCol];
            int stackIndex = col.Pieces.Count - 1;
            float y = baseY + stackIndex * pieceSpacing;
            piece.transform.position = new Vector3(col.X, y, 0);
        }

        UpdateUI();
    }

    private int FindNearestColumn(float x)
    {
        int nearest = 0;
        float minDist = float.MaxValue;
        
        for (int i = 0; i < _columns.Count; i++)
        {
            float dist = Mathf.Abs(x - _columns[i].X);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = i;
            }
        }
        return nearest;
    }

    private bool CanPlaceOn(Piece piece, int columnIndex)
    {
        var col = _columns[columnIndex];
        if (col.Pieces.Count == 0) return true;
        return col.Pieces.Peek().Size > piece.Size;
    }

    private void CheckWin()
    {
        var lastCol = _columns[columnsCount - 1];
        if (lastCol.Pieces.Count == _allPieces.Count)
        {
            _isPlaying = false;
            ShowWin();
        }
    }

    private void CheckMoveLimit()
    {
        var level = _levels[_currentLevel];
        if (level.moveLimit > 0 && _moveCount > level.moveLimit)
        {
            GameOver("Лимит ходов!");
        }
    }

    private void GameOver(string reason)
    {
        _isPlaying = false;
        // На макете нет экрана проигрыша, поэтому просто перезапускаем уровень
        Debug.Log($"Game Over: {reason}");
        RestartLevel();
    }

    private void UpdateUI()
    {
        if (_currentState != GameState.Game) return;

        var level = _levels[_currentLevel];
        
        // Обновление таймера
        if (level.timeLimitSeconds > 0)
        {
            int minutes = Mathf.FloorToInt(_timeLeft / 60);
            int seconds = Mathf.CeilToInt(_timeLeft % 60);
            _timerText.text = $"Time: {minutes:00}:{seconds:00}";
        }
        else
        {
            _timerText.text = "Time: ∞";
        }
        
        // Обновление счетчика ходов
        if (_movesText != null)
        {
            _movesText.text = $"Moves: {_moveCount}";
        }
    }

    public void RestartLevel()
    {
        StartLevel(_currentLevel);
    }

    public void NextLevel()
    {
        if (_currentLevel < _levels.Length - 1)
            StartLevel(_currentLevel + 1);
        else
            ShowLevelSelect();
    }

    private class Column
    {
        public GameObject GameObject;
        public float X;
        public Stack<Piece> Pieces;
    }
}
