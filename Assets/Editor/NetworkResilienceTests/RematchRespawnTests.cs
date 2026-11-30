using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unite.Multiplayer;
using Unity.Services.Multiplayer;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class RematchRespawnTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private ScriptableObject map;
    private Component coordinator;
    private PropertyInfo catalogInstance;
    private PropertyInfo lobbyInstance;
    private object oldCatalog;
    private object oldLobby;

    private static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(assembly => assembly.GetType(name)).First(type => type != null);
    private static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    private static object Value(object variable) => variable.GetType().GetProperty("Value").GetValue(variable);
    private static void SetValue(object variable, object value) => variable.GetType().GetProperty("Value").SetValue(variable, value);

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Same-lobby rematch regression");
        root.SetActive(false);
        var catalogType = GameType("CharactersList");
        var lobbyType = GameType("LobbyController");
        catalogInstance = catalogType.GetProperty("Instance");
        lobbyInstance = lobbyType.GetProperty("Instance");
        oldCatalog = catalogInstance.GetValue(null);
        oldLobby = lobbyInstance.GetValue(null);

        map = ScriptableObject.CreateInstance(GameType("MapInfo"));
        map.GetType().GetField("resultScreenScene").SetValue(map, SceneManager.GetActiveScene().name);
        var maps = Array.CreateInstance(map.GetType(), 1);
        maps.SetValue(map, 0);
        var catalog = root.AddComponent(catalogType);
        Set(catalog, "maps", maps);
        catalogInstance.SetValue(null, catalog);

        var lobby = root.AddComponent(lobbyType);
        var player = new GameSessionPlayer("rematch-player");
        var view = new GameSessionView();
        view.Players.Add(player);
        view.Data["SelectedMap"] = new SessionProperty(Convert.ToBase64String(BitConverter.GetBytes((short)0)));
        Set(lobby, "localPlayer", player);
        Set(lobby, "partyLobby", view);
        lobbyInstance.SetValue(null, lobby);

        coordinator = root.AddComponent(GameType("PlayerNetworkManager"));
        coordinator.GetType().GetProperty("IsOwner").SetValue(coordinator, true);
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(root);
        UnityEngine.Object.DestroyImmediate(map);
        catalogInstance.SetValue(null, oldCatalog);
        lobbyInstance.SetValue(null, oldLobby);
        LogAssert.NoUnexpectedReceived();
    }

    private void LeaveResults() => coordinator.GetType().GetMethod("OnSceneUnloaded", Private)
        .Invoke(coordinator, new object[] { SceneManager.GetActiveScene() });

    private float EarlyGameRespawnTime() => (float)GameType("RespawnSystem").GetMethod("CalculateRespawnTime")
        .Invoke(null, new object[] { 0, Get(coordinator, "killsSinceLastDeath"), Get(coordinator, "pointsSinceLastDeath"), 590f });

    [TestCase(16, 480, 20f)]
    [TestCase(0, 0, 0.5f)]
    public void ReturningToSameLobbyClearsStreaksAndBothDeathTimers(int kills, int points, float timer)
    {
        // Reuse the persistent coordinator for several matches, without a menu visit.
        for (int match = 0; match < 3; match++)
        {
            Set(coordinator, "killsSinceLastDeath", kills);
            Set(coordinator, "pointsSinceLastDeath", points);
            Set(coordinator, "localDeathTimer", timer);
            SetValue(Get(coordinator, "deathTimer"), timer);
            Set(coordinator, "matchStarted", true);
            SetValue(Get(coordinator, "isInResultScreen"), true);
            coordinator.GetType().GetMethod("OnGoalScored", Private).Invoke(coordinator, new object[] { points });

            if (kills > 0) Assert.That(EarlyGameRespawnTime(), Is.GreaterThan(4f));
            LeaveResults();

            Assert.That(Get(coordinator, "killsSinceLastDeath"), Is.EqualTo(0));
            Assert.That(Get(coordinator, "pointsSinceLastDeath"), Is.EqualTo(0));
            Assert.That(Get(coordinator, "localDeathTimer"), Is.EqualTo(5f));
            Assert.That(Value(Get(coordinator, "deathTimer")), Is.EqualTo(5f));
            Assert.That(Get(coordinator, "matchStarted"), Is.False);
            Assert.That(Value(Get(coordinator, "isInResultScreen")), Is.False);
            Assert.That(EarlyGameRespawnTime(), Is.EqualTo(4f), "The first early-game death must have no previous-match penalty.");
            var stats = coordinator.GetType().GetProperty("PlayerStats").GetValue(coordinator);
            Assert.That(stats.GetType().GetField("score").GetValue(stats), Is.EqualTo(0));
            Assert.That(stats.GetType().GetField("playerId").GetValue(stats).ToString(), Is.EqualTo("rematch-player"));
        }
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void OtherClientsAndUnrelatedSceneUnloadsDoNotResetLocalStreaks(bool owner, bool resultsScene)
    {
        coordinator.GetType().GetProperty("IsOwner").SetValue(coordinator, owner);
        if (!resultsScene) map.GetType().GetField("resultScreenScene").SetValue(map, "Another result scene");
        Set(coordinator, "killsSinceLastDeath", 10);
        Set(coordinator, "pointsSinceLastDeath", 300);
        Set(coordinator, "localDeathTimer", 20f);
        SetValue(Get(coordinator, "deathTimer"), 20f);

        LeaveResults();

        Assert.That(Get(coordinator, "killsSinceLastDeath"), Is.EqualTo(10));
        Assert.That(Get(coordinator, "pointsSinceLastDeath"), Is.EqualTo(300));
        Assert.That(Get(coordinator, "localDeathTimer"), Is.EqualTo(20f));
        Assert.That(Value(Get(coordinator, "deathTimer")), Is.EqualTo(20f));
    }

    [Test]
    public void HealingUpdatesTheSettlementStatWithoutChangingOtherStatsAndResetsForRematches()
    {
        var statsType = GameType("PlayerStats");
        var stats = Activator.CreateInstance(statsType, "rematch-player", (ushort)2, (ushort)3,
            (ushort)4, (ushort)100, (uint)1500, (uint)2000, (uint)50);
        SetValue(Get(coordinator, "playerStats"), stats);
        SetValue(Get(coordinator, "lobbyPlayerId"), statsType.GetField("playerId").GetValue(stats));
        var recordHealing = coordinator.GetType().GetMethod("OnPlayerHeal", Private);
        recordHealing.Invoke(coordinator, new object[] { 300 });
        recordHealing.Invoke(coordinator, new object[] { 125 });
        recordHealing.Invoke(coordinator, new object[] { 0 });
        recordHealing.Invoke(coordinator, new object[] { -100 });
        var updated = Value(Get(coordinator, "playerStats"));
        Assert.That(statsType.GetField("healingDone").GetValue(updated), Is.EqualTo(475));
        foreach (var field in statsType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.Name != "healingDone") Assert.That(field.GetValue(updated), Is.EqualTo(field.GetValue(stats)), field.Name);
        }

        LeaveResults();
        Assert.That(statsType.GetField("healingDone").GetValue(Value(Get(coordinator, "playerStats"))), Is.EqualTo(0));
    }

    [Test]
    public void NonOwnersCannotRecordHealingForAnotherPlayer()
    {
        coordinator.GetType().GetProperty("IsOwner").SetValue(coordinator, false);
        coordinator.GetType().GetMethod("OnPlayerHeal", Private).Invoke(coordinator, new object[] { 300 });
        var stats = Value(Get(coordinator, "playerStats"));
        Assert.That(stats.GetType().GetField("healingDone").GetValue(stats), Is.EqualTo(0));
    }

    [TestCase(0, false, 10f)]
    [TestCase(4, false, 12f)]
    [TestCase(20, false, 20f)]
    [TestCase(0, true, 5f)]
    [TestCase(4, true, 7f)]
    [TestCase(20, true, 15f)]
    public void ElectrodeVolleyballExpandsDeathTimerBeforeFinalStretchAndRestoresFiveSecondBaselineAfter(
        int kills, bool finalStretch, float expectedSeconds)
    {
        var volleyballMap = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Maps/ElectrodeVolleyball.asset");
        Assert.That(volleyballMap, Is.Not.Null);

        var maps = Array.CreateInstance(volleyballMap.GetType(), 1);
        maps.SetValue(volleyballMap, 0);
        Set(catalogInstance.GetValue(null), "maps", maps);

        var managerType = GameType("VolleyballManager");
        var managerInstanceProp = managerType.GetProperty("Instance");
        var previousManager = managerInstanceProp.GetValue(null);
        var managerHost = new GameObject("volleyball respawn fixture");
        managerHost.SetActive(false);

        try
        {
            var manager = managerHost.AddComponent(managerType);
            managerInstanceProp.SetValue(null, manager);
            Set(manager, "finalStretchTriggered", finalStretch);

            var actual = (float)GameType("RespawnSystem").GetMethod("CalculateRespawnTime")
                .Invoke(null, new object[] { 14, kills, 0, 180f });
            Assert.That(actual, Is.EqualTo(expectedSeconds));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(managerHost);
            managerInstanceProp.SetValue(null, previousManager);
        }
    }

    [Test]
    public void ElectrodeVolleyballFinalStretchSyncedNetworkVariableAlsoRestoresBaseline()
    {
        var volleyballMap = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Maps/ElectrodeVolleyball.asset");
        Assert.That(volleyballMap, Is.Not.Null);

        var maps = Array.CreateInstance(volleyballMap.GetType(), 1);
        maps.SetValue(volleyballMap, 0);
        Set(catalogInstance.GetValue(null), "maps", maps);

        var managerType = GameType("VolleyballManager");
        var managerInstanceProp = managerType.GetProperty("Instance");
        var previousManager = managerInstanceProp.GetValue(null);
        var managerHost = new GameObject("volleyball synced final stretch fixture");
        managerHost.SetActive(false);

        try
        {
            var manager = managerHost.AddComponent(managerType);
            managerInstanceProp.SetValue(null, manager);
            Set(manager, "finalStretchTriggered", false);
            var isFinalStretchField = managerType.GetField("isFinalStretch", Private);
            isFinalStretchField.SetValue(manager, Activator.CreateInstance(isFinalStretchField.FieldType, new object[] {
                true,
                Enum.Parse(GameType("Unity.Netcode.NetworkVariableReadPermission"), "Everyone"),
                Enum.Parse(GameType("Unity.Netcode.NetworkVariableWritePermission"), "Server") }));

            var actual = (float)GameType("RespawnSystem").GetMethod("CalculateRespawnTime")
                .Invoke(null, new object[] { 14, 0, 0, 180f });
            Assert.That(actual, Is.EqualTo(5f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(managerHost);
            managerInstanceProp.SetValue(null, previousManager);
        }
    }
}
