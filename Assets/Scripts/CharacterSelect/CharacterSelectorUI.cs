using System.Collections.Generic;
using Unite.UI.ControllerNavigation;
using UnityEngine;

public class CharacterSelectorUI : MonoBehaviour
{
    [SerializeField] private GameObject characterPrefab;
    [SerializeField] private Transform characterSpawnPoint;

    public List<CharacterSelectIcon> InitializeUI()
    {
        List<CharacterSelectIcon> characterSelectIcons = new List<CharacterSelectIcon>();

        foreach (var character in CharactersList.Instance.Characters)
        {
            if (character.Hidden)
            {
                continue;
            }

            GameObject characterIcon = Instantiate(characterPrefab, characterSpawnPoint);
            characterIcon.GetComponent<CharacterSelectIcon>().Initialize(character);
            characterSelectIcons.Add(characterIcon.GetComponent<CharacterSelectIcon>());
        }

        if (characterSpawnPoint != null)
        {
            var group = characterSpawnPoint.GetComponent<ControllerNavigationGroup>();
            if (group == null)
            {
                group = characterSpawnPoint.gameObject.AddComponent<ControllerNavigationGroup>();
                group.Configure(ControllerNavigationGroupLayout.Grid);
            }
            group.MarkDirty();
        }

        ControllerNavigationManager.Instance?.RequestFocusRefresh();
        return characterSelectIcons;
    }
}
