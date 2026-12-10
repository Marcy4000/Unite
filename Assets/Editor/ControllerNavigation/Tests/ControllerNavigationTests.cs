using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Unite.Editor.ControllerNavigation.Tests
{
    public class ControllerNavigationTests
    {
        private const BindingFlags AllFlags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> spawnedObjects = new List<Object>();

        private static Type NavType(string shortName)
        {
            string fullName = "Unite.UI.ControllerNavigation." + shortName;
            return AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(fullName))
                .FirstOrDefault(t => t != null);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = spawnedObjects.Count - 1; i >= 0; i--)
            {
                if (spawnedObjects[i] != null)
                {
                    Object.DestroyImmediate(spawnedObjects[i]);
                }
            }
            spawnedObjects.Clear();
        }

        private GameObject Track(GameObject go)
        {
            spawnedObjects.Add(go);
            return go;
        }

        [Test]
        public void AutoDetectClassifiesSwitchAndStandardControllersAccurately()
        {
            var resolver = NavType("ControllerInputResolver");
            Assert.That(resolver, Is.Not.Null);
            var classify = resolver.GetMethod("IsNintendoSwitchDevice", AllFlags);

            Assert.That((bool)classify.Invoke(null, new object[] { "SwitchProControllerHID", "SwitchProControllerHID", "SwitchProControllerHID", "Nintendo", "Pro Controller" }), Is.True);
            Assert.That((bool)classify.Invoke(null, new object[] { "Gamepad", "Gamepad", "Wireless Gamepad", "Nintendo Co., Ltd.", "Joy-Con (L/R)" }), Is.True);
            Assert.That((bool)classify.Invoke(null, new object[] { "NPad", "NPad", "NPad", "Nintendo", "Switch" }), Is.True);

            Assert.That((bool)classify.Invoke(null, new object[] { "XInputController", "XInputControllerWindows", "Xbox Controller", "Microsoft", "Xbox Wireless Controller" }), Is.False);
            Assert.That((bool)classify.Invoke(null, new object[] { "DualSenseGamepadHID", "DualSenseGamepadHID", "DualSense", "Sony Interactive Entertainment", "DualSense Wireless Controller" }), Is.False);
            Assert.That((bool)classify.Invoke(null, new object[] { "Gamepad", "Gamepad", "Generic Gamepad", "Logitech", "F310" }), Is.False);
        }

        [Test]
        public void ApplySubmitCancelBindingsSwapsEastAndSouthForNintendoSwitch()
        {
            var resolver = NavType("ControllerInputResolver");
            var layoutEnum = NavType("ControllerLayoutType");
            var apply = resolver.GetMethod("ApplySubmitCancelBindings", AllFlags);

            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            spawnedObjects.Add(asset);
            var uiMap = asset.AddActionMap("UI");
            var submit = uiMap.AddAction("Submit", InputActionType.Button);
            submit.AddBinding("*/{Submit}");
            var cancel = uiMap.AddAction("Cancel", InputActionType.Button);
            cancel.AddBinding("*/{Cancel}");

            object switchLayout = Enum.Parse(layoutEnum, "NintendoSwitch");
            apply.Invoke(null, new object[] { asset, switchLayout });

            Assert.That(submit.bindings.Any(b => b.effectivePath == "<Gamepad>/buttonEast"), Is.True, "Switch Submit should bind buttonEast (A).");
            Assert.That(cancel.bindings.Any(b => b.effectivePath == "<Gamepad>/buttonSouth"), Is.True, "Switch Cancel should bind buttonSouth (B).");

            object standardLayout = Enum.Parse(layoutEnum, "Standard");
            apply.Invoke(null, new object[] { asset, standardLayout });

            Assert.That(submit.bindings.Any(b => b.effectivePath == "<Gamepad>/buttonSouth"), Is.True, "Standard Submit should bind buttonSouth.");
            Assert.That(cancel.bindings.Any(b => b.effectivePath == "<Gamepad>/buttonEast"), Is.True, "Standard Cancel should bind buttonEast.");
        }

        [Test]
        public void DefaultThemeAndRootPrefabAssetsAreCompleteAndValid()
        {
            var theme = Resources.Load<ScriptableObject>("ControllerNavigation/DefaultControllerPromptTheme");
            Assert.That(theme, Is.Not.Null, "DefaultControllerPromptTheme.asset must exist in Resources/ControllerNavigation/");

            var themeType = theme.GetType();
            Assert.That(themeType.GetField("roundedRectFrameSprite").GetValue(theme), Is.Not.Null);
            Assert.That(themeType.GetField("pillFrameSprite").GetValue(theme), Is.Not.Null);
            Assert.That(themeType.GetField("circleFrameSprite").GetValue(theme), Is.Not.Null);
            Assert.That(themeType.GetField("arrowSprite").GetValue(theme), Is.Not.Null);
            Assert.That(themeType.GetField("promptFont").GetValue(theme), Is.Not.Null);

            var buttonEnum = NavType("ControllerPromptButton");
            var getSprite = themeType.GetMethod("GetButtonSprite", AllFlags);
            string[] requiredButtons = { "Confirm", "Cancel", "ActionX", "ActionY", "LeftBumper", "RightBumper", "LeftTrigger", "RightTrigger", "Plus", "Minus" };
            foreach (var btnName in requiredButtons)
            {
                var sprite = getSprite.Invoke(theme, new[] { Enum.Parse(buttonEnum, btnName) }) as Sprite;
                Assert.That(sprite, Is.Not.Null, $"Missing button prompt sprite for {btnName}");
            }

            var rootPrefab = Resources.Load<GameObject>("ControllerNavigation/ControllerNavigationRoot");
            Assert.That(rootPrefab, Is.Not.Null, "ControllerNavigationRoot.prefab must exist in Resources/ControllerNavigation/");
            Assert.That(rootPrefab.GetComponent(NavType("ControllerNavigationManager")), Is.Not.Null);
            Assert.That(rootPrefab.GetComponentInChildren(NavType("ControllerFocusOverlay"), true), Is.Not.Null);
            Assert.That(rootPrefab.GetComponentInChildren(NavType("ControllerPromptBarUI"), true), Is.Not.Null);
        }

        [Test]
        public void NavigationGroupWiresGridAndBoundaryEscapesCorrectly()
        {
            var container = Track(new GameObject("GridContainer", typeof(RectTransform)));
            var escapeLeftBtn = Track(new GameObject("SidebarTab", typeof(RectTransform), typeof(Button))).GetComponent<Button>();

            var buttons = new Button[6];
            for (int i = 0; i < buttons.Length; i++)
            {
                var item = new GameObject($"Cell_{i}", typeof(RectTransform), typeof(Button));
                item.transform.SetParent(container.transform, false);
                buttons[i] = item.GetComponent<Button>();
            }

            var groupType = NavType("ControllerNavigationGroup");
            var layoutEnum = NavType("ControllerNavigationGroupLayout");
            var group = container.AddComponent(groupType);

            groupType.GetMethod("Configure", AllFlags).Invoke(group, new object[]
            {
                Enum.Parse(layoutEnum, "Grid"),
                false,
                false,
                3,
                true
            });
            groupType.GetMethod("SetEscapeTargets", AllFlags).Invoke(group, new object[] { null, null, escapeLeftBtn, null });
            groupType.GetMethod("RebuildNavigation", AllFlags).Invoke(group, null);

            // Row 0: [0, 1, 2], Row 1: [3, 4, 5]
            Assert.That(buttons[0].navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            Assert.That(buttons[0].navigation.selectOnRight, Is.EqualTo(buttons[1]));
            Assert.That(buttons[0].navigation.selectOnDown, Is.EqualTo(buttons[3]));
            Assert.That(buttons[0].navigation.selectOnLeft, Is.EqualTo(escapeLeftBtn));
            Assert.That(buttons[3].navigation.selectOnLeft, Is.EqualTo(escapeLeftBtn));
            Assert.That(buttons[3].navigation.selectOnUp, Is.EqualTo(buttons[0]));
            Assert.That(buttons[4].navigation.selectOnLeft, Is.EqualTo(buttons[3]));
            Assert.That(buttons[4].navigation.selectOnRight, Is.EqualTo(buttons[5]));
        }

        [Test]
        public void ActionBindingHidesAndBlocksWhenTargetButtonIsInactiveOrDisabled()
        {
            var buttonGo = Track(new GameObject("FilterButton", typeof(RectTransform), typeof(Button)));
            var button = buttonGo.GetComponent<Button>();
            bool clicked = false;
            button.onClick.AddListener(() => clicked = true);

            var bindingType = NavType("ControllerActionBinding");
            var binding = Activator.CreateInstance(bindingType);
            bindingType.GetField("targetButton").SetValue(binding, button);
            bindingType.GetField("promptLabel").SetValue(binding, "Filter");

            var isAvailable = bindingType.GetMethod("IsAvailable", AllFlags);
            var tryInvoke = bindingType.GetMethod("TryInvoke", AllFlags);

            Assert.That((bool)isAvailable.Invoke(binding, null), Is.True);
            Assert.That((bool)tryInvoke.Invoke(binding, null), Is.True);
            Assert.That(clicked, Is.True);

            clicked = false;
            button.interactable = false;
            Assert.That((bool)isAvailable.Invoke(binding, null), Is.False);
            Assert.That((bool)tryInvoke.Invoke(binding, null), Is.False);
            Assert.That(clicked, Is.False);

            button.interactable = true;
            buttonGo.SetActive(false);
            Assert.That((bool)isAvailable.Invoke(binding, null), Is.False);
        }

        [Test]
        public void PlayerProfilePrefabHasSerializedControllerNavigationComponents()
        {
            var profilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/PlayerProfile/PlayerProfileMenu.prefab");
            Assert.That(profilePrefab, Is.Not.Null);
            var scopeComp = profilePrefab.GetComponent(NavType("ControllerMenuScope"));
            Assert.That(scopeComp, Is.Not.Null,
                "PlayerProfileMenu.prefab should have an Inspector-editable ControllerMenuScope on its root.");
            var menuActions = scopeComp.GetType().GetProperty("MenuActions").GetValue(scopeComp) as IList;
            Assert.That(menuActions, Is.Not.Null);
            Assert.That(menuActions.Count, Is.GreaterThanOrEqualTo(2),
                "PlayerProfileMenu.prefab should have serialized Inspector-editable Menu Actions (Edit Card & Filter).");
            Assert.That(profilePrefab.GetComponentsInChildren(NavType("ControllerFocusTarget"), true).Length, Is.GreaterThanOrEqualTo(3),
                "PlayerProfileMenu.prefab should have ControllerFocusTarget components on its sidebar tabs.");
            Assert.That(profilePrefab.GetComponentsInChildren(NavType("ControllerNavigationGroup"), true).Length, Is.GreaterThanOrEqualTo(2),
                "PlayerProfileMenu.prefab should have ControllerNavigationGroup components on its Match History list and Most Picked grid.");

            var scrollbars = profilePrefab.GetComponentsInChildren<Scrollbar>(true);
            foreach (var sb in scrollbars)
            {
                Assert.That(sb.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                    $"Scrollbar '{sb.name}' in PlayerProfileMenu.prefab should not be selectable in navigation.");
            }
        }

        [Test]
        public void ControllerMenuScopeExcludesShortcutAndCancelButtonsFromNavigation()
        {
            var root = Track(new GameObject("MenuRoot", typeof(RectTransform)));
            var backGo = new GameObject("BackBtn", typeof(RectTransform), typeof(Button));
            backGo.transform.SetParent(root.transform, false);
            var backBtn = backGo.GetComponent<Button>();

            var shortcutGo = new GameObject("FilterBtn", typeof(RectTransform), typeof(Button));
            shortcutGo.transform.SetParent(root.transform, false);
            var shortcutBtn = shortcutGo.GetComponent<Button>();

            var normalGo = new GameObject("PlayBtn", typeof(RectTransform), typeof(Button));
            normalGo.transform.SetParent(root.transform, false);
            var normalBtn = normalGo.GetComponent<Button>();

            var scopeType = NavType("ControllerMenuScope");
            var buttonEnum = NavType("ControllerPromptButton");
            var scope = root.AddComponent(scopeType);

            scopeType.GetMethod("Configure", AllFlags).Invoke(scope, new object[]
            {
                "TestScope", 10, null, backBtn, "Back", true, true, true, true, false, null
            });
            scopeType.GetMethod("SetRuntimeButtonAction", AllFlags).Invoke(scope, new object[]
            {
                Enum.Parse(buttonEnum, "ActionX"), "Filter", shortcutBtn, null, 30, false
            });
            scopeType.GetMethod("ApplyControllerActionExclusions", AllFlags).Invoke(scope, null);

            Assert.That(backBtn.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                "Cancel button bound to B should be excluded from stick navigation.");
            Assert.That(shortcutBtn.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                "Shortcut button bound to X should be excluded from stick navigation.");
            Assert.That(normalBtn.navigation.mode, Is.Not.EqualTo(Navigation.Mode.None),
                "Regular stick-navigable button should retain navigation.");

            var isHandled = scopeType.GetMethod("IsHandledByControllerAction", AllFlags);
            Assert.That((bool)isHandled.Invoke(scope, new object[] { backBtn }), Is.True);
            Assert.That((bool)isHandled.Invoke(scope, new object[] { shortcutBtn }), Is.True);
            Assert.That((bool)isHandled.Invoke(scope, new object[] { normalBtn }), Is.False);
        }

        [Test]
        public void FocusTargetSupportsPerButtonFrameAndArrowOverrides()
        {
            var btnGo = Track(new GameObject("CustomFrameBtn", typeof(RectTransform), typeof(Button)));
            var targetType = NavType("ControllerFocusTarget");
            var target = btnGo.AddComponent(targetType);

            var theme = Resources.Load<ScriptableObject>("ControllerNavigation/DefaultControllerPromptTheme");
            var sampleSprite = theme.GetType().GetField("circleFrameSprite").GetValue(theme) as Sprite;
            var arrowSprite = theme.GetType().GetField("arrowSprite").GetValue(theme) as Sprite;
            Assert.That(sampleSprite, Is.Not.Null);

            targetType.GetMethod("ConfigureFrameOverrides", AllFlags).Invoke(target, new object[]
            {
                sampleSprite,
                (Color?)Color.cyan,
                (Image.Type?)Image.Type.Sliced,
                (float?)2.5f,
                null,
                (Vector2?)new Vector2(3f, -2f)
            });
            targetType.GetMethod("ConfigureArrowOverrides", AllFlags).Invoke(target, new object[]
            {
                arrowSprite,
                (Color?)Color.yellow,
                (Vector2?)new Vector2(44f, 44f),
                (float?)12f,
                (float?)9f,
                (float?)0.35f
            });

            Assert.That(targetType.GetProperty("CustomFrameSprite").GetValue(target), Is.EqualTo(sampleSprite));
            Assert.That(targetType.GetProperty("OverrideFrameColor").GetValue(target), Is.True);
            Assert.That(targetType.GetProperty("FrameColor").GetValue(target), Is.EqualTo(Color.cyan));
            Assert.That(targetType.GetProperty("OverridePixelsPerUnitMultiplier").GetValue(target), Is.True);
            Assert.That(targetType.GetProperty("FramePixelsPerUnitMultiplier").GetValue(target), Is.EqualTo(2.5f));
            Assert.That(targetType.GetProperty("FrameOffset").GetValue(target), Is.EqualTo(new Vector2(3f, -2f)));
            Assert.That(targetType.GetProperty("OverrideArrowSize").GetValue(target), Is.True);
            Assert.That(targetType.GetProperty("ArrowSize").GetValue(target), Is.EqualTo(new Vector2(44f, 44f)));
            Assert.That(targetType.GetProperty("OverrideArrowWave").GetValue(target), Is.True);
            Assert.That(targetType.GetProperty("ArrowWaveAmplitude").GetValue(target), Is.EqualTo(9f));
        }

        [Test]
        public void NavigationGroupSkipsScrollbarsAndControllerOnlyButtons()
        {
            var container = Track(new GameObject("ListContainer", typeof(RectTransform)));
            var scopeType = NavType("ControllerMenuScope");
            var scope = container.AddComponent(scopeType);

            var btn1 = new GameObject("Item1", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            btn1.transform.SetParent(container.transform, false);

            var scrollbar = new GameObject("Scrollbar", typeof(RectTransform), typeof(Scrollbar)).GetComponent<Scrollbar>();
            scrollbar.transform.SetParent(container.transform, false);

            var shortcutBtn = new GameObject("ShortcutBtn", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            shortcutBtn.transform.SetParent(container.transform, false);

            var btn2 = new GameObject("Item2", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            btn2.transform.SetParent(container.transform, false);

            scopeType.GetMethod("RegisterControllerOnlySelectable", AllFlags).Invoke(scope, new object[] { shortcutBtn, false });

            var groupType = NavType("ControllerNavigationGroup");
            var group = container.AddComponent(groupType);
            groupType.GetMethod("RebuildNavigation", AllFlags).Invoke(group, null);

            var items = groupType.GetProperty("Items").GetValue(group) as IReadOnlyList<Selectable>;
            Assert.That(items, Is.Not.Null);
            Assert.That(items.Count, Is.EqualTo(2));
            Assert.That(items[0], Is.EqualTo(btn1));
            Assert.That(items[1], Is.EqualTo(btn2));
            Assert.That(btn1.navigation.selectOnDown, Is.EqualTo(btn2));
            Assert.That(btn2.navigation.selectOnUp, Is.EqualTo(btn1));
        }

        [Test]
        public void ControllerModeDisablesInputFieldAutoActivationAndScrollbarNavigation()
        {
            var root = Track(new GameObject("GuardTestRoot", typeof(RectTransform)));
            var inputGo = new GameObject("NameInput", typeof(RectTransform), typeof(TMPro.TMP_InputField));
            inputGo.transform.SetParent(root.transform, false);
            var tmpInput = inputGo.GetComponent<TMPro.TMP_InputField>();
            tmpInput.shouldActivateOnSelect = true;

            var scrollGo = new GameObject("VerticalScrollbar", typeof(RectTransform), typeof(Scrollbar));
            scrollGo.transform.SetParent(root.transform, false);
            var sb = scrollGo.GetComponent<Scrollbar>();
            var sbNav = sb.navigation;
            sbNav.mode = Navigation.Mode.Automatic;
            sb.navigation = sbNav;

            var mgrGo = Track(new GameObject("TestControllerNavMgr"));
            var mgrType = NavType("ControllerNavigationManager");
            var mgr = mgrGo.AddComponent(mgrType);

            mgrType.GetMethod("SyncControllerSelectableGuards", AllFlags).Invoke(mgr, new object[] { true });

            Assert.That(tmpInput.shouldActivateOnSelect, Is.False,
                "Controller mode should prevent InputFields from auto-activating text editing on selection.");
            Assert.That(sb.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                "Controller mode should disable navigation on Scrollbar components.");

            mgrType.GetMethod("RestoreInputFieldActivationSettings", AllFlags).Invoke(mgr, null);
            Assert.That(tmpInput.shouldActivateOnSelect, Is.True,
                "Leaving controller mode should restore InputField.shouldActivateOnSelect.");
        }

        [Test]
        public void ConfinedSubmenuScopeIsolatesUnderlyingMenuButtonsAndRestoresOnClose()
        {
            var baseMenu = Track(new GameObject("BaseMenu", typeof(RectTransform)));
            var baseBtn = new GameObject("BaseButton", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            baseBtn.transform.SetParent(baseMenu.transform, false);

            var subMenu = Track(new GameObject("SubMenu", typeof(RectTransform)));
            var subBtn = new GameObject("SubButton", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            subBtn.transform.SetParent(subMenu.transform, false);

            var scopeType = NavType("ControllerMenuScope");
            var subScope = subMenu.AddComponent(scopeType);
            scopeType.GetMethod("Configure", AllFlags).Invoke(subScope, new object[]
            {
                "SubMenu", 30, subBtn, null, "Back", true, true, false, true, false, null
            });

            var mgrGo = Track(new GameObject("TestIsolationMgr"));
            var mgrType = NavType("ControllerNavigationManager");
            var mgr = mgrGo.AddComponent(mgrType);

            mgrType.GetMethod("SyncOutOfScopeNavigationIsolation", AllFlags).Invoke(mgr, new object[] { subScope, true });

            Assert.That(baseBtn.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                "Buttons in menus underneath an active confined submenu should be suppressed from navigation.");
            Assert.That(subBtn.navigation.mode, Is.Not.EqualTo(Navigation.Mode.None),
                "Buttons inside the active submenu must remain navigable.");

            mgrType.GetMethod("RestoreOutOfScopeNavigation", AllFlags).Invoke(mgr, null);
            Assert.That(baseBtn.navigation.mode, Is.EqualTo(Navigation.Mode.Automatic),
                "Closing the submenu should restore navigation on underlying menu buttons.");
        }
    }
}
