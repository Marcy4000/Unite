using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class WildPokemonCampTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private Component camp;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Camp schedule regression");
        root.SetActive(false);
        camp = root.AddComponent(FindType("WildPokemonCamp"));
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(root);

    [Test]
    public void FixedWavesSkipWhileAnyMemberIsAlive()
    {
        Set("spawnTimesRemaining", new[] { 530f, 440f, 350f });

        Assert.That(SpawnDue(69, false), Is.False);
        Assert.That(SpawnDue(70, false), Is.True);
        Assert.That(SpawnDue(160, true), Is.False);
        Assert.That(SpawnDue(165, false), Is.False);
        Assert.That(SpawnDue(250, false), Is.True);
        Assert.That(SpawnDue(300, false), Is.False);
    }

    [Test]
    public void CooldownStartsWhenTheLastMemberIsDefeated()
    {
        Set("spawnTimesRemaining", new[] { 480f });
        Set("respawnCooldown", 90f);

        Assert.That(SpawnDue(120, false), Is.True);
        Assert.That(SpawnDue(150, true), Is.False);
        Assert.That(SpawnDue(170, false), Is.False);
        Assert.That(SpawnDue(259, false), Is.False);
        Assert.That(SpawnDue(260, false), Is.True);
    }

    [Test]
    public void GoalChangesAffectFutureWavesButKeepThePendingTimeAndPosition()
    {
        Set("spawnTimesRemaining", new[] { 530f, 440f, 350f });
        var goalType = FindType("GoalZone");
        var goalObject = new GameObject("Lane goal");
        goalObject.transform.SetParent(root.transform);
        goalObject.transform.localPosition = new Vector3(-14, 2, -1);
        var goal = goalObject.AddComponent(goalType);
        var goals = Array.CreateInstance(goalType, 1);
        goals.SetValue(goal, 0);
        Set("firstSideGoals", goals);

        var ruleType = camp.GetType().GetNestedType("GoalSpawnRule", BindingFlags.NonPublic);
        var rule = Activator.CreateInstance(ruleType);
        var shifted = new Vector3(-14, 0, -1);
        ruleType.GetField("moreGoalsLost").SetValue(rule, 1);
        ruleType.GetField("secondsEarlier").SetValue(rule, 25f);
        var rules = Array.CreateInstance(ruleType, 1);
        rules.SetValue(rule, 0);
        Set("goalSpawnRules", rules);

        Assert.That(SpawnDue(70, false), Is.True);
        Assert.That(SpawnDue(90, false), Is.False);

        var status = goalType.GetField("goalStatus", Private).GetValue(goal);
        var value = status.GetType().GetProperty("Value");
        value.SetValue(status, Enum.Parse(value.PropertyType, "Destroyed"));

        Assert.That(SpawnDue(135, false), Is.False);
        Assert.That(SpawnDue(160, false), Is.True);
        Assert.That(GetOffset(), Is.EqualTo(Vector3.zero));
        Assert.That(SpawnDue(175, false), Is.False);
        Assert.That(SpawnDue(224, false), Is.False);
        Assert.That(SpawnDue(225, false), Is.True);
        Assert.That(GetOffset(), Is.EqualTo(shifted));
    }

    private bool SpawnDue(float now, bool hasLivingMember)
    {
        return (bool)camp.GetType().GetMethod("IsSpawnDue", Private)
            .Invoke(camp, new object[] { now, 600f, hasLivingMember });
    }

    private Vector3 GetOffset() => (Vector3)camp.GetType().GetField("pendingOffset", Private).GetValue(camp);

    private void Set(string name, object value) => camp.GetType().GetField(name, Private).SetValue(camp, value);

    private static Type FindType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(assembly => assembly.GetType(name)).First(type => type != null);
}
