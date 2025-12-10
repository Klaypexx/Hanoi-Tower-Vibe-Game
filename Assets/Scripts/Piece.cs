using UnityEngine;

/// <summary>
/// Фишка Ханойской башни.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(BoxCollider2D))]
public class Piece : MonoBehaviour
{
    public int Size { get; private set; }
    public int CurrentColumn { get; set; }
    public BoxCollider2D Collider { get; private set; }
    public SpriteRenderer Renderer { get; private set; }

    private GameManager _manager;

    public void Initialize(int size, GameManager manager)
    {
        Size = size;
        _manager = manager;
        Renderer = GetComponent<SpriteRenderer>();
        Collider = GetComponent<BoxCollider2D>();
    }

    public void SetSortingOrder(int order)
    {
        if (Renderer != null)
            Renderer.sortingOrder = order;
    }
}
