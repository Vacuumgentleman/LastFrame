using UnityEngine;

public class MenuCursorController : MonoBehaviour
{
    [SerializeField] private Texture2D cursorTexture;
    [SerializeField] private Vector2 hotspot = new Vector2(2, 2);

    private void OnEnable()
    {
        Cursor.SetCursor(cursorTexture, hotspot, CursorMode.ForceSoftware);
    }

    private void OnDisable()
    {
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
    }
}