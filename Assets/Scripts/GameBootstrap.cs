using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>
/// Точка входа - создаёт игру при запуске сцены.
/// </summary>
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        // Если GameManager уже есть в сцене, не создаём новый
        if (Object.FindObjectOfType<GameManager>() != null)
            return;

        // Создаём корневой объект игры
        var root = new GameObject("HanoiTower");
        Object.DontDestroyOnLoad(root);
        root.AddComponent<GameManager>();

        // Создаём EventSystem если его нет (для UI)
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }
    }
}
