using UnityEngine;
using TMPro;

public class TutorialSign : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField, TextArea(3, 10)] private string _tutorialText = "Press E to interact";
    [SerializeField] private float _fadeSpeed = 5f;

    [Header("References")]
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private TextMeshProUGUI _textElement;

    private bool _isPlayerInside;

    private void Start()
    {
        if (_textElement != null)
        {
            _textElement.text = _tutorialText;
        }

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
        }
    }

    private void Update()
    {
        float targetAlpha = _isPlayerInside ? 1f : 0f;
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, _fadeSpeed * Time.deltaTime);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        if (target != null && other == target.Collider)
        {
            _isPlayerInside = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var target = EnemyPlayerTarget.Active;
        if (target != null && other == target.Collider)
        {
            _isPlayerInside = false;
        }
    }
}
