using System;
using System.Collections.Generic;
using Unite.UI.ControllerNavigation;
using UnityEngine;

public class PokemonListIcons : MonoBehaviour
{
    [SerializeField] private GameObject pokemonIconPrefab;
    [SerializeField] private Transform pokemonIconParent;

    private List<CharacterSelectIcon> icons = new List<CharacterSelectIcon>();
    private ControllerNavigationGroup gridGroup;

    public void Initialize(Action<CharacterInfo> onClickAction)
    {
        foreach (var icon in icons)
        {
            Destroy(icon.gameObject);
        }

        icons.Clear();

        foreach (var pokemon in CharactersList.Instance.Characters)
        {
            if (pokemon.Hidden)
                continue;

            var iconObj = Instantiate(pokemonIconPrefab, pokemonIconParent);
            var icon = iconObj.GetComponent<CharacterSelectIcon>();

            icon.Initialize(pokemon);
            icon.OnCharacterSelected += onClickAction;
            icons.Add(icon);
        }

        if (pokemonIconParent != null)
        {
            gridGroup = pokemonIconParent.GetComponent<ControllerNavigationGroup>();
            if (gridGroup == null)
            {
                gridGroup = pokemonIconParent.gameObject.AddComponent<ControllerNavigationGroup>();
                gridGroup.Configure(ControllerNavigationGroupLayout.Grid);
            }
            gridGroup.MarkDirty();
        }

        onClickAction?.Invoke(CharactersList.Instance.Characters[0]);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }
}
