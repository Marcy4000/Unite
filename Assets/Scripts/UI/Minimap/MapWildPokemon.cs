using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class MapWildPokemon : MonoBehaviour
{
    [SerializeField] private Image icon;

    private MinimapIcon minimapIcon;

    private WildPokemonSpawner wildPokemon;

    public MinimapIcon MinimapIcon => minimapIcon;

    private void Awake() => minimapIcon = GetComponent<MinimapIcon>();

    public void Initialize(WildPokemonSpawner wildPokemon)
    {
        this.wildPokemon = wildPokemon;
        StartCoroutine(SetInitialPosition());

        wildPokemon.OnShouldDestroyIcon += DestroyIcon;
    }

    public void EnlargeDot(float extraPixels)
    {
        RectTransform dot = icon.rectTransform;
        dot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, dot.rect.width + extraPixels);
        dot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, dot.rect.height + extraPixels);
    }

    private IEnumerator SetInitialPosition()
    {
        yield return new WaitForEndOfFrame();
        minimapIcon.UpdateIconPosition(wildPokemon.transform.position);
    }

    public void HideIcon()
    {
        icon.gameObject.SetActive(false);
    }

    public void ShowIcon()
    {
        icon.gameObject.SetActive(true);
    }

    public void SetVisibility(bool isVisible)
    {
        icon.gameObject.SetActive(isVisible);
    }

    private void DestroyIcon()
    {
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (wildPokemon != null) wildPokemon.OnShouldDestroyIcon -= DestroyIcon;
    }
}
