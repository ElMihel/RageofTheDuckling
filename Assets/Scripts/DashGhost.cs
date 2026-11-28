using UnityEngine;

// Nachbild beim Dash: verblasst und verschwindet von selbst.
// Wird vom DuckController erzeugt, muss nirgends hingezogen werden.
public class DashGhost : MonoBehaviour
{
    public float lifetime = 0.2f;

    SpriteRenderer sr;
    Color startColor;
    float t;

    // Startfarbe merken
    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr) startColor = sr.color;
    }

    // Langsam durchsichtig werden, danach löschen
    void Update()
    {
        t += Time.deltaTime;
        if (sr)
        {
            Color c = startColor;
            c.a = Mathf.Lerp(startColor.a, 0f, t / lifetime);
            sr.color = c;
        }
        if (t >= lifetime) Destroy(gameObject);
    }
}