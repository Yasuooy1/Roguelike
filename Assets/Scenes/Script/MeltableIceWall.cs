using UnityEngine;

public class MeltableIceWall : MonoBehaviour
{
    public float autoMeltDuration = 6f;

    private static Sprite _iceWallSprite;
    private bool isMelted = false;

    public static GameObject CreateWall(Vector3 position, float width = 1.1f, float height = 3.0f)
    {
        if (_iceWallSprite == null)
        {
            Texture2D tex = new Texture2D(32, 64, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    bool border = (x <= 1 || x >= 30 || y <= 1 || y >= 62);
                    bool shine = ((x + y) % 14 == 0 || (x + y) % 14 == 1);
                    if (border)
                        tex.SetPixel(x, y, new Color(0.85f, 0.97f, 1f, 1f));
                    else if (shine)
                        tex.SetPixel(x, y, new Color(0.75f, 0.95f, 1f, 0.92f));
                    else
                        tex.SetPixel(x, y, new Color(0.35f, 0.78f, 0.98f, 0.85f));
                }
            }
            tex.Apply();
            _iceWallSprite = Sprite.Create(tex, new Rect(0, 0, 32, 64), new Vector2(0.5f, 0.5f), 32f);
        }

        GameObject wallObj = new GameObject("MeltableIceWall");
        wallObj.transform.position = new Vector3(position.x, position.y, 0f);
        wallObj.transform.localScale = new Vector3(width, height * 0.5f, 1f);

        SpriteRenderer sr = wallObj.AddComponent<SpriteRenderer>();
        sr.sprite = _iceWallSprite;
        sr.sortingOrder = 26;

        BoxCollider2D col = wallObj.AddComponent<BoxCollider2D>();
        col.isTrigger = false;

        wallObj.AddComponent<MeltableIceWall>();
        return wallObj;
    }

    void Start()
    {
        Destroy(gameObject, autoMeltDuration);
    }

    public bool TryMelt(string playerRecipe)
    {
        if (isMelted) return false;

        if (!string.IsNullOrEmpty(playerRecipe) && playerRecipe.Contains("Fire"))
        {
            isMelted = true;
            Destroy(gameObject);
            return true;
        }

        return false;
    }
}
