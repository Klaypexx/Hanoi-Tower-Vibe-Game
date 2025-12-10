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
    private Text _levelText;
    private Text _timerText;
    private Text _movesText;
    private Text _messageText;
    private Button _restartBtn;
    private Button _nextBtn;

    // Состояние игры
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
        StartLevel(0);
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
        // Это более эффективно и избегает проблем с перекрытием коллайдеров
        // Используем bounds вместо OverlapPoint для правильной работы с масштабированными коллайдерами
        Piece bestMatch = null;
        float highestY = float.MinValue;
        
        foreach (var col in _columns)
        {
            if (col.Pieces.Count > 0)
            {
                Piece topPiece = col.Pieces.Peek();
                if (topPiece != null && topPiece.Collider != null)
                {
                    // Проверяем через bounds, который учитывает масштабирование
                    Bounds bounds = topPiece.Collider.bounds;
                    if (bounds.Contains(worldPos))
                    {
                        // Если несколько фишек содержат точку, выбираем самую верхнюю (по Y)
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
        
        // Если не нашли среди верхних, проверяем все остальные (на случай бага)
        var sortedPieces = new List<Piece>(_allPieces);
        sortedPieces.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
        
        foreach (var piece in sortedPieces)
        {
            if (piece != null && piece.Collider != null)
            {
                Bounds bounds = piece.Collider.bounds;
                if (bounds.Contains(worldPos))
                {
                    return piece;
                }
            }
        }
        return null;
    }

    private void SetupCamera()
    {
        if (_camera != null)
        {
            _camera.orthographic = true;
            _camera.orthographicSize = 6f;
            _camera.backgroundColor = new Color(0.12f, 0.14f, 0.18f);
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
        // Очистка старых колонок
        foreach (var col in _columns)
        {
            if (col.GameObject != null)
                Destroy(col.GameObject);
        }
        _columns.Clear();

        // Создание колонок
        float totalWidth = (columnsCount - 1) * columnSpacing;
        float startX = -totalWidth / 2f;

        for (int i = 0; i < columnsCount; i++)
        {
            float x = startX + i * columnSpacing;
            
            // Основание колонки
            var baseGo = new GameObject($"ColumnBase_{i}");
            baseGo.transform.position = new Vector3(x, baseY - 0.3f, 0);
            baseGo.transform.SetParent(transform);

            var baseRenderer = baseGo.AddComponent<SpriteRenderer>();
            baseRenderer.sprite = CreateSprite(3f, 0.3f);
            baseRenderer.color = new Color(0.25f, 0.28f, 0.32f);
            baseRenderer.sortingOrder = 0;

            // Стержень
            var rodGo = new GameObject($"ColumnRod_{i}");
            rodGo.transform.position = new Vector3(x, baseY + 2f, 0);
            rodGo.transform.SetParent(transform);

            var rodRenderer = rodGo.AddComponent<SpriteRenderer>();
            rodRenderer.sprite = CreateSprite(0.15f, 4.5f);
            rodRenderer.color = new Color(0.35f, 0.38f, 0.42f);
            rodRenderer.sortingOrder = 0;

            _columns.Add(new Column
            {
                GameObject = baseGo,
                X = x,
                Pieces = new Stack<Piece>()
            });
        }
    }

    private void CreateUI()
    {
        // Canvas
        var canvasGo = new GameObject("GameCanvas");
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        canvasGo.AddComponent<GraphicRaycaster>();

        // Верхняя панель
        var topPanel = CreatePanel("TopPanel", _canvas.transform, 
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), 
            new Vector2(0, -20), new Vector2(800, 60));

        // Тексты в верхней панели
        _levelText = CreateLabel(topPanel.transform, "LevelText", 
            new Vector2(0, 0.5f), new Vector2(20, 0), "Уровень: 1", 24, TextAnchor.MiddleLeft);
        
        _timerText = CreateLabel(topPanel.transform, "TimerText", 
            new Vector2(0.5f, 0.5f), new Vector2(0, 0), "Время: 60", 24, TextAnchor.MiddleCenter);
        
        _movesText = CreateLabel(topPanel.transform, "MovesText", 
            new Vector2(1f, 0.5f), new Vector2(-20, 0), "Ходы: 0", 24, TextAnchor.MiddleRight);

        // Центральное сообщение
        _messageText = CreateLabel(_canvas.transform, "MessageText",
            new Vector2(0.5f, 0.5f), new Vector2(0, 100), "", 48, TextAnchor.MiddleCenter);
        _messageText.color = Color.yellow;

        // Кнопки внизу
        _restartBtn = CreateButton(_canvas.transform, "RestartBtn",
            new Vector2(0.5f, 0), new Vector2(-100, 50), new Vector2(160, 50), "Рестарт");
        _restartBtn.onClick.AddListener(RestartLevel);

        _nextBtn = CreateButton(_canvas.transform, "NextBtn",
            new Vector2(0.5f, 0), new Vector2(100, 50), new Vector2(160, 50), "Далее");
        _nextBtn.onClick.AddListener(NextLevel);
        _nextBtn.interactable = false;
    }

    private GameObject CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        
        var img = go.AddComponent<Image>();
        img.color = new Color(0, 0, 0, 0.5f);
        
        return go;
    }

    private Text CreateLabel(Transform parent, string name, Vector2 anchor, Vector2 pos, string text, int fontSize, TextAnchor alignment)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(300, 50);

        var label = go.AddComponent<Text>();
        label.text = text;
        label.fontSize = fontSize;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.alignment = alignment;
        label.color = Color.white;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;

        return label;
    }

    private Button CreateButton(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string text)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        var img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.5f, 0.8f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(go.transform, false);
        
        var labelRect = labelGo.AddComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        var label = labelGo.AddComponent<Text>();
        label.text = text;
        label.fontSize = 22;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;

        return btn;
    }

    private void StartLevel(int levelIndex)
    {
        _currentLevel = Mathf.Clamp(levelIndex, 0, _levels.Length - 1);
        var level = _levels[_currentLevel];

        // Сброс перетаскивания
        _draggedPiece = null;

        // Очистка фишек
        foreach (var piece in _allPieces)
        {
            if (piece != null)
                Destroy(piece.gameObject);
        }
        _allPieces.Clear();
        
        foreach (var col in _columns)
            col.Pieces.Clear();

        // Сброс состояния
        _timeLeft = level.timeLimitSeconds;
        _moveCount = 0;
        _isPlaying = true;
        _messageText.text = "";
        _nextBtn.interactable = false;

        // Создание фишек (снизу вверх, от большой к маленькой)
        int count = level.pieceCount;
        for (int i = count; i >= 1; i--)
        {
            CreatePiece(i, count);
        }

        UpdateUI();
    }

    private void CreatePiece(int size, int maxSize)
    {
        // Размер фишки зависит от её номера
        // size=1 (самая маленькая, верхняя) должна быть minWidth
        // size=maxSize (самая большая, нижняя) должна быть maxWidth
        float minWidth = 0.8f;
        float maxWidth = 2.5f;
        
        // Инвертируем: большие номера -> большие размеры
        // size=1 → t=0 → minWidth (маленькая)
        // size=maxSize → t=1 → maxWidth (большая)
        float t = maxSize > 1 ? (float)(size - 1) / (maxSize - 1) : 0f;
        float width = Mathf.Lerp(minWidth, maxWidth, t);

        var go = new GameObject($"Piece_{size}");
        go.transform.SetParent(transform);

        var piece = go.AddComponent<Piece>();
        piece.Initialize(size, this);

        // Создаём спрайт с реальным размером фишки (без масштабирования transform)
        // Это гарантирует, что коллайдер точно соответствует визуальному размеру
        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = CreateSprite(width, pieceHeight);
        renderer.color = piecePalette[(size - 1) % piecePalette.Length];
        renderer.sortingOrder = 10 + size;

        // НЕ масштабируем transform - спрайт уже правильного размера
        go.transform.localScale = Vector3.one;

        // Размер коллайдера задаём точно в реальных единицах (соответствует спрайту)
        var collider = go.GetComponent<BoxCollider2D>();
        collider.size = new Vector2(width, pieceHeight);

        _allPieces.Add(piece);
        PlacePieceOnColumn(piece, 0);
    }

    private Sprite CreateSprite(float width, float height)
    {
        // Создаём текстуру с правильным соотношением сторон
        // Используем достаточно большое разрешение для качества
        int texWidth = Mathf.Max(8, Mathf.RoundToInt(64 * (width / height)));
        int texHeight = 64;
        
        var tex = new Texture2D(texWidth, texHeight);
        var pixels = new Color[texWidth * texHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        
        // ppu рассчитываем по высоте, чтобы высота была правильной
        // ширина автоматически будет правильной благодаря соотношению сторон текстуры
        float ppu = texHeight / height;
        return Sprite.Create(tex, new Rect(0, 0, texWidth, texHeight), new Vector2(0.5f, 0.5f), ppu);
    }

    private void PlacePieceOnColumn(Piece piece, int columnIndex)
    {
        var col = _columns[columnIndex];
        col.Pieces.Push(piece);
        piece.CurrentColumn = columnIndex;

        int stackIndex = col.Pieces.Count - 1;
        float y = baseY + stackIndex * pieceSpacing;
        piece.transform.position = new Vector3(col.X, y, 0);
    }

    public bool CanPickUp(Piece piece)
    {
        if (!_isPlaying) return false;

        var col = _columns[piece.CurrentColumn];
        return col.Pieces.Count > 0 && col.Pieces.Peek() == piece;
    }

    private void OnPieceDropped(Piece piece, Vector3 dropPosition)
    {
        int originCol = piece.CurrentColumn;
        int targetCol = FindNearestColumn(dropPosition.x);

        if (CanPlaceOn(piece, targetCol))
        {
            // Убираем из старой колонки
            _columns[originCol].Pieces.Pop();
            
            // Добавляем в новую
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
            // Возврат на место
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
        // Победа если все фишки на последней колонке
        var lastCol = _columns[columnsCount - 1];
        if (lastCol.Pieces.Count == _allPieces.Count)
        {
            _isPlaying = false;
            _messageText.text = "ПОБЕДА!";
            _messageText.color = Color.green;
            _nextBtn.interactable = _currentLevel < _levels.Length - 1;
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
        _messageText.text = reason;
        _messageText.color = Color.red;
    }

    private void UpdateUI()
    {
        var level = _levels[_currentLevel];
        
        _levelText.text = $"Уровень: {_currentLevel + 1}/{_levels.Length}";
        
        if (level.timeLimitSeconds > 0)
            _timerText.text = $"Время: {Mathf.CeilToInt(_timeLeft)}с";
        else
            _timerText.text = "Время: ∞";

        if (level.moveLimit > 0)
            _movesText.text = $"Ходы: {_moveCount}/{level.moveLimit}";
        else
            _movesText.text = $"Ходы: {_moveCount}";
    }

    public void RestartLevel()
    {
        StartLevel(_currentLevel);
    }

    public void NextLevel()
    {
        if (_currentLevel < _levels.Length - 1)
            StartLevel(_currentLevel + 1);
    }

    private class Column
    {
        public GameObject GameObject;
        public float X;
        public Stack<Piece> Pieces;
    }
}
