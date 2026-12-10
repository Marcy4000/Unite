using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Unite.Multiplayer;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;

public class OpenWorldLobbyTests
{
    private static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(assembly => assembly.GetType(name)).First(type => type != null);

    [Test]
    public void SocialDiscoveryCannotMatchNormalMatchLobbies()
    {
        Assert.That(OpenWorldLobbyRules.Version, Is.Not.EqualTo(SessionCompatibility.Current));
        Assert.That(OpenWorldLobbyRules.SessionType, Is.Not.EqualTo("UniteGame"));
        Assert.That(OpenWorldLobbyRules.IsCompatible(new Dictionary<string, SessionProperty>
        {
            [SessionCompatibility.PropertyName] = new SessionProperty(SessionCompatibility.Current)
        }), Is.False);
    }

    [Test]
    public void SocialDiscoveryRequiresStyleAndVersion()
    {
        var properties = new Dictionary<string, SessionProperty>
        {
            [SessionCompatibility.PropertyName] = new SessionProperty(OpenWorldLobbyRules.Version),
            [OpenWorldLobbyRules.StyleProperty] = new SessionProperty(OpenWorldLobbyRules.Style)
        };
        Assert.That(OpenWorldLobbyRules.IsCompatible(properties), Is.True);
        properties.Remove(OpenWorldLobbyRules.StyleProperty);
        Assert.That(OpenWorldLobbyRules.IsCompatible(properties), Is.False);
        Assert.That(OpenWorldLobbyRules.IsCompatible(null), Is.False);
    }

    [Test]
    public void SocialQuickJoinFiltersRequireSpaceAndUnlockedCity()
    {
        var filters = OpenWorldLobbyRules.BrowserFilters();
        Assert.That(filters.Count, Is.EqualTo(4));
        Assert.That(filters.Any(filter => filter.Field == FilterField.AvailableSlots && filter.Value == "0" &&
            filter.Operation == FilterOperation.Greater), Is.True);
        Assert.That(filters.Any(filter => filter.Field == FilterField.IsLocked && filter.Value == "0"), Is.True);
        Assert.That(filters.Any(filter => filter.Field == FilterField.StringIndex1 && filter.Value == OpenWorldLobbyRules.Version), Is.True);
        Assert.That(filters.Any(filter => filter.Field == FilterField.StringIndex2 && filter.Value == OpenWorldLobbyRules.Style), Is.True);
    }

    [TestCase("ChineseLobby", true)]
    [TestCase("LobbyScene", true)]
    [TestCase("BootScene", false)]
    [TestCase("CharacterSelect", false)]
    [TestCase("RemoatStadium", false)]
    public void OnlyHomeScenesAreRecognizedAsHome(string name, bool expected)
    {
        Assert.That(GameType("LobbyController").GetMethod("IsHomeScene").Invoke(null, new object[] { name }), Is.EqualTo(expected));
    }

    [TestCase("LobbyScene", "LobbyScene", 1, false)]
    [TestCase("ChineseLobby", "ChineseLobby", 1, false)]
    [TestCase("LobbyScene", "LobbyScene", 2, true)]
    [TestCase("LobbyScene", "LobbyScene", 3, true)]
    [TestCase("ChineseLobby", "ChineseLobby", 2, true)]
    [TestCase("LobbyScene", "ChineseLobby", 1, true)]
    [TestCase("ChineseLobby", "LobbyScene", 1, true)]
    [TestCase("GameResults", "LobbyScene", 2, true)]
    [TestCase("RacingGameResults", "LobbyScene", 2, true)]
    [TestCase("UniteRoyaleGameResults", "LobbyScene", 2, true)]
    public void ReturningHomeReloadsWhenResultsAreStillLoaded(string activeScene, string targetScene,
        int loadedSceneCount, bool expected)
    {
        var method = GameType("LobbyController").GetMethod("ShouldReloadHomeScene",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        Assert.That(method.Invoke(null, new object[] { activeScene, targetScene, loadedSceneCount }), Is.EqualTo(expected));
    }

    [Test]
    public void MigrationRestoresOnlyValidStablePlayerRecords()
    {
        var root = new GameObject("City migration fixture");
        try
        {
            var type = GameType("OpenWorldLobbyController");
            var controller = root.AddComponent(type);
            var json = "{\"version\":1,\"worldVersion\":\"" + OpenWorldLobbyRules.Version + "\",\"trainers\":[{\"playerId\":\"trainer-a\",\"position\":{\"x\":2,\"y\":0.3,\"z\":5},\"yaw\":90}," +
                "{\"playerId\":\"\",\"position\":{\"x\":1,\"y\":0,\"z\":1},\"yaw\":0}," +
                "{\"playerId\":\"fallen\",\"position\":{\"x\":0,\"y\":-99,\"z\":0},\"yaw\":0}]}";
            type.GetMethod("Apply").Invoke(controller, new object[] { Encoding.UTF8.GetBytes(json) });
            var bytes = (byte[])type.GetMethod("Generate").Invoke(controller, null);
            var restored = Encoding.UTF8.GetString(bytes);
            StringAssert.Contains("trainer-a", restored);
            StringAssert.DoesNotContain("fallen", restored);
            type.GetMethod("Apply").Invoke(controller, new object[] { Encoding.UTF8.GetBytes("{\"version\":2,\"trainers\":[]}") });
            Assert.That((byte[])type.GetMethod("Generate").Invoke(controller, null), Is.EqualTo(bytes));
            type.GetMethod("Apply").Invoke(controller, new object[] { new byte[65537] });
            Assert.That((byte[])type.GetMethod("Generate").Invoke(controller, null), Is.EqualTo(bytes));
            type.GetMethod("Apply").Invoke(controller, new object[] { Encoding.UTF8.GetBytes(json.Replace(OpenWorldLobbyRules.Version, "old-world-version")) });
            StringAssert.DoesNotContain("trainer-a", Encoding.UTF8.GetString((byte[])type.GetMethod("Generate").Invoke(controller, null)));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [TestCase(null, false)]
    [TestCase("old-world-version", false)]
    [TestCase("current", true)]
    public void CachedLocalPoseRequiresCurrentOpenWorldVersion(string version, bool expected)
    {
        var type = GameType("OpenWorldTrainerAvatar");
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        var names = new[] { "lastLocalPosition", "lastLocalYaw", "lastLocalPlayerId", "hasLocalPosition", "lastLocalPoseVersion" };
        var fields = names.Select(name => type.GetField(name, flags)).ToArray();
        var previous = fields.Select(field => field.GetValue(null)).ToArray();
        try
        {
            fields[0].SetValue(null, new Vector3(2f, 0.3f, 5f));
            fields[1].SetValue(null, 90f);
            fields[2].SetValue(null, "trainer-a");
            fields[3].SetValue(null, true);
            fields[4].SetValue(null, version == "current" ? OpenWorldLobbyRules.Version : version);
            var pose = new object[] { "trainer-a", Vector3.zero, 0f };
            Assert.That(type.GetMethod("TryGetLocalPose").Invoke(null, pose), Is.EqualTo(expected));
            Assert.That(pose[1], Is.EqualTo(expected ? new Vector3(2f, 0.3f, 5f) : Vector3.zero));
            Assert.That(pose[2], Is.EqualTo(expected ? 90f : 0f));
        }
        finally
        {
            for (int index = 0; index < fields.Length; index++) fields[index].SetValue(null, previous[index]);
        }
    }

    [TestCase(float.NaN, 0f, 0f, 0f, false)]
    [TestCase(0f, 0f, float.PositiveInfinity, 0f, false)]
    [TestCase(0f, 0f, 0f, float.NaN, false)]
    [TestCase(0f, -40f, 0f, 0f, false)]
    [TestCase(2f, 0.3f, 5f, 90f, true)]
    public void MigrationRejectsNonFiniteOrOutOfBoundsPoses(float x, float y, float z, float yaw, bool expected)
    {
        var type = GameType("OpenWorldLobbyController");
        var record = Activator.CreateInstance(type.GetNestedType("TrainerPosition"));
        record.GetType().GetField("playerId").SetValue(record, "trainer-a");
        record.GetType().GetField("position").SetValue(record, new Vector3(x, y, z));
        record.GetType().GetField("yaw").SetValue(record, yaw);
        Assert.That(type.GetMethod("IsValidPosition").Invoke(null, new[] { record }), Is.EqualTo(expected));
    }

    [Test]
    public void LateRosterConnectionsWaitInsteadOfBeingRejected()
    {
        WithAdmissionController((controller, approve) =>
        {
            var response = Approve(controller, approve, 4, "late-trainer");
            Assert.That(response.GetType().GetField("Pending").GetValue(response), Is.True);
            Assert.That(response.GetType().GetField("Approved").GetValue(response), Is.False);
            Assert.That(response.GetType().GetField("CreatePlayerObject").GetValue(response), Is.False);
        });
    }

    [Test]
    public void HostApprovalCannotWaitForItsOwnSessionCreation()
    {
        WithAdmissionController((controller, approve) =>
        {
            var response = Approve(controller, approve, 0, "host-trainer");
            Assert.That(response.GetType().GetField("Pending").GetValue(response), Is.False);
            Assert.That(response.GetType().GetField("Approved").GetValue(response), Is.True);
        });
    }

    [Test]
    public void DuplicateOrInvalidAdmissionCannotClaimAnotherAvatar()
    {
        WithAdmissionController((controller, approve) =>
        {
            Approve(controller, approve, 4, "trainer-a");
            foreach (var id in new[] { "trainer-a", "", new string('x', 129) })
            {
                var response = Approve(controller, approve, 5, id);
                Assert.That(response.GetType().GetField("Pending").GetValue(response), Is.False);
                Assert.That(response.GetType().GetField("Approved").GetValue(response), Is.False);
            }
        });
    }

    [Test]
    public void CancelingCityEntryStopsAdmissionEvenBeforeNetworkingStarts()
    {
        WithAdmissionController((controller, approve) =>
        {
            controller.GetType().GetMethod("CancelPendingConnection").Invoke(controller, null);
            var response = Approve(controller, approve, 0, "host-trainer");
            Assert.That(response.GetType().GetField("Pending").GetValue(response), Is.False);
            Assert.That(response.GetType().GetField("Approved").GetValue(response), Is.False);
        });
    }

    [Test]
    public void TrainerMovementUsesNormalizedCameraRelativeInput()
    {
        var method = GameType("OpenWorldTrainerAvatar").GetMethod("CalculatePlanarMovement", BindingFlags.Static | BindingFlags.NonPublic);
        var forward = (Vector3)method.Invoke(null, new object[] { Vector2.up, 90f });
        Assert.That(Vector3.Distance(forward, Vector3.right), Is.LessThan(0.0001f));
        var diagonal = (Vector3)method.Invoke(null, new object[] { new Vector2(5f, 5f), 0f });
        Assert.That(diagonal.magnitude, Is.EqualTo(1f).Within(0.0001f));
    }

    [Test]
    public void SocialAvatarAndSceneAreRegisteredWithoutChangingBootScene()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Lobby/OpenWorldTrainer.prefab");
        Assert.That(prefab, Is.Not.Null);
        var components = prefab.GetComponents<Component>().Select(component => component.GetType().Name).ToArray();
        Assert.That(components, Does.Contain("NetworkObject"));
        Assert.That(components, Does.Contain("ClientNetworkTransform"));
        Assert.That(components, Does.Contain("OpenWorldTrainerAvatar"));
        Assert.That(components, Does.Not.Contain("PlayerNetworkManager"));
        Assert.That(components, Does.Not.Contain("PlayerManager"));
        Assert.That(prefab.GetComponent<CharacterController>(), Is.Not.Null);
        var list = new SerializedObject(AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/DefaultNetworkPrefabs.asset"));
        var entries = list.FindProperty("List");
        Assert.That(Enumerable.Range(0, entries.arraySize).Any(index =>
            entries.GetArrayElementAtIndex(index).FindPropertyRelative("Prefab").objectReferenceValue == prefab), Is.True);
        Assert.That(EditorBuildSettings.scenes[0].path, Is.EqualTo("Assets/Scenes/BootScene.unity"));
        Assert.That(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == "Assets/Scenes/ChineseLobby.unity"), Is.True);
    }

    [Test]
    public void MissingMembersGetGraceAndReconnectResetsTheirDeadline()
    {
        WithAdmissionController((controller, _) =>
        {
            var observe = controller.GetType().GetMethod("ObserveAbsentMember", BindingFlags.Instance | BindingFlags.NonPublic);
            bool Missing(string id, bool connected, float now) =>
                (bool)observe.Invoke(controller, new object[] { id, connected, now });
            Assert.That(Missing("joining", false, 10f), Is.False);
            Assert.That(Missing("joining", false, 69f), Is.False);
            Assert.That(Missing("joining", false, 70f), Is.True);
            Assert.That(Missing("joining", true, 71f), Is.False);
            Assert.That(Missing("joining", false, 100f), Is.False);
            Assert.That(Missing("joining", false, 159f), Is.False);
            Assert.That(Missing("joining", false, 160f), Is.True);
            Assert.That(Missing("another", false, 160f), Is.False);
        });
    }

    [Test]
    public void CityChatExcludesSessionMembersWithoutLiveOwners()
    {
        var lobby = new GameSessionView();
        var local = new GameSessionPlayer("local");
        local.Data["OwnerID"] = new PlayerProperty("0");
        var remote = new GameSessionPlayer("remote");
        remote.Data["OwnerID"] = new PlayerProperty("4");
        lobby.Players.AddRange(new[] { local, remote, new GameSessionPlayer("ghost") });
        GameType("OpenWorldLobbyController").GetMethod("FilterConnectedChatPlayers",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { lobby });
        Assert.That(lobby.Players.Select(player => player.Id), Is.EqualTo(new[] { "local", "remote" }));
    }

    [TestCase(0, "BootScene", LoadSceneMode.Single, true)]
    [TestCase(16, "ChineseLobby", LoadSceneMode.Single, true)]
    [TestCase(-1, "ChineseLobbyMap", LoadSceneMode.Additive, false)]
    [TestCase(-1, "RuntimeScene", LoadSceneMode.Single, false)]
    public void SceneSynchronizationExcludesScenesOutsideBuildSettings(int sceneIndex, string sceneName,
        LoadSceneMode mode, bool expected)
    {
        var method = GameType("OpenWorldLobbyController").GetMethod("ShouldSynchronizeScene",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);
        Assert.That(method.Invoke(null, new object[] { sceneIndex, sceneName, mode }), Is.EqualTo(expected));
    }

    [Test]
    public void MemberBeingRemovedCannotReconnectIntoTheRemovalRequest()
    {
        WithAdmissionController((controller, approve) =>
        {
            controller.GetType().GetField("removingMember", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(controller, "departed");
            var response = Approve(controller, approve, 5, "departed");
            Assert.That(response.GetType().GetField("Pending").GetValue(response), Is.False);
            Assert.That(response.GetType().GetField("Approved").GetValue(response), Is.False);
        });
    }

    private static void WithAdmissionController(Action<Component, MethodInfo> test)
    {
        var root = new GameObject("City admission fixture");
        try
        {
            var type = GameType("OpenWorldLobbyController");
            var controller = root.AddComponent(type);
            type.GetField("localPlayer", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(controller, new GameSessionPlayer("host-trainer"));
            test(controller, type.GetMethod("ApproveConnection", BindingFlags.Instance | BindingFlags.NonPublic));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static object Approve(Component controller, MethodInfo method, ulong clientId, string playerId)
    {
        var request = Activator.CreateInstance(method.GetParameters()[0].ParameterType);
        request.GetType().GetField("Payload").SetValue(request, Encoding.UTF8.GetBytes(playerId));
        request.GetType().GetField("ClientNetworkId").SetValue(request, clientId);
        var response = Activator.CreateInstance(method.GetParameters()[1].ParameterType);
        method.Invoke(controller, new[] { request, response });
        return response;
    }
}
