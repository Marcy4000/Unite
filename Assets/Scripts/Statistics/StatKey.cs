namespace Unite.Statistics
{
    /// <summary>
    /// Canonical identifiers for every tracked gameplay statistic.
    /// Explicit numeric values are kept stable for serialized configs (missions, achievements, menus).
    /// </summary>
    public enum StatKey : ushort
    {
        None = 0,

        // Core (1-99)
        Kills = 1,
        Deaths = 2,
        Assists = 3,
        PointsScored = 4,
        DamageDealtToPlayers = 5,
        DamageTakenFromPlayers = 6,
        HealingDone = 7,

        // Expanded Combat (100-199)
        DamageDealtToWilds = 100,
        DamageDealtToObjectives = 101,
        DamageDealtTotal = 102,
        DamageTakenTotal = 103,
        HealthDamageDealtToPlayers = 104,
        ShieldDamageDealtToPlayers = 105,
        CriticalHitsDealt = 106,
        CriticalHitsToPlayers = 107,
        HealingDoneToSelf = 108,
        HealingDoneToAllies = 109,
        HealingReceivedFromAllies = 110,
        HealingReceivedFromEnvironment = 111,
        ShieldsGrantedToSelf = 112,
        ShieldsGrantedToAllies = 113,
        ShieldDamageAbsorbed = 114,
        HindrancesInflicted = 115,
        HindranceDurationInflictedMs = 116,
        HindrancesSuffered = 117,
        FirstBlood = 118,
        HighestKillSpree = 119,
        MaxMultiKill = 120,
        DoubleKills = 121,
        TripleKills = 122,
        QuadraKills = 123,
        PentaKills = 124,
        SoloKills = 125,
        ShutdownKills = 126,
        TimeSpentDeadSeconds = 127,
        TimeInCombatSeconds = 128,

        // Wilds & Objectives (200-299)
        WildPokemonKills = 200,
        ObjectivesSecured = 201,
        ObjectiveAssists = 202,
        ZapdosSecured = 203,
        RayquazaSecured = 204,
        DrednawSecured = 205,
        RotomSecured = 206,
        RegisteelSecured = 207,
        RegiceSecured = 208,
        RegirockSecured = 209,
        RedBuffsClaimed = 210,
        BlueBuffsClaimed = 211,

        // Progression (300-399)
        FinalLevel = 300,
        TotalExpEarned = 301,
        EvolutionsCompleted = 302,

        // Scoring & Map Interaction (400-499)
        GoalsScoredCount = 400,
        LargestSingleScore = 401,
        FinalStretchPointsScored = 402,
        OvercapPointsScored = 403,
        GoalZonesDestroyed = 404,
        ScoringAttemptsInterrupted = 405,
        AeosEnergyCollected = 406,
        AeosEnergyDroppedOnDeath = 407,
        HealBerriesEaten = 408,
        SpeedBerriesEaten = 409,
        BigJumpPadUses = 410,
        SmallJumpPadUses = 411,
        RecallsCompleted = 412,
        QuickChatsSent = 413,
        DistanceTraveledMeters = 414,

        // Actions & Abilities (500-599)
        BasicAttacksPerformed = 500,
        MoveAUses = 501,
        MoveBUses = 502,
        UniteMoveUses = 503,
        BattleItemUses = 504,

        // Electrode Volleyball (600-649)
        VolleyballHits = 600,
        VolleyballReturns = 601,
        VolleyballPointsScored = 602,

        // Psyduck Racing (650-699)
        RaceLapsCompleted = 650,
        RaceItemBoxesCollected = 651,
        RaceEnergyPickups = 652,
        RaceDashPadsUsed = 653,
        RaceFinishTimeMs = 654,
        RacePlacement = 655,

        // Unite Royale (700-749)
        RoyalePlacement = 700
    }

    public enum StatCategory : byte
    {
        Core = 0,
        Combat = 1,
        Objectives = 2,
        Progression = 3,
        ScoringAndMap = 4,
        Actions = 5,
        Volleyball = 6,
        Racing = 7,
        Royale = 8
    }

    public enum StatAggregation : byte
    {
        Sum = 0,
        Max = 1,
        MinNonZero = 2
    }

    public enum StatUnit : byte
    {
        Count = 0,
        Points = 1,
        Damage = 2,
        Healing = 3,
        Shield = 4,
        Experience = 5,
        Level = 6,
        Seconds = 7,
        Milliseconds = 8,
        Meters = 9,
        Placement = 10
    }

    public enum MatchModeKind : byte
    {
        StandardTimed = 0,
        StandardTimeless = 1,
        ElectrodeVolleyball = 2,
        UniteRoyale = 3,
        PsyduckRacing = 4
    }

    public enum MatchLobbyKind : byte
    {
        Custom = 0,
        Matchmaking = 1
    }

    public enum MatchOutcome : byte
    {
        Unknown = 0,
        Win = 1,
        Loss = 2,
        Draw = 3
    }
}
