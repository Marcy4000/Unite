using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Unite.Statistics;
using UnityEngine;

/// <summary>
/// Compact binary + GZip codec for transferring a trainer's rank and career profile
/// on demand between peers in the Open World Lobby.
/// </summary>
public sealed class OpenWorldTrainerProfileSnapshot
{
    public const byte FormatVersion = 1;
    public const int MaxCompressedBytes = 128 * 1024;
    public const int MaxDecompressedBytes = 2 * 1024 * 1024;
    public const int MaxSlices = 512;
    public const int MaxRecentMatches = CareerStatisticsData.DefaultMaxRecentMatches;
    public const int MaxParticipantsPerMatch = 16;
    private const int MaxStringLength = 256;

    public bool HasRankData { get; }
    public PlayerRankData RankData { get; }
    public CareerStatisticsData CareerData { get; }

    public OpenWorldTrainerProfileSnapshot(bool hasRankData, PlayerRankData rankData, CareerStatisticsData careerData)
    {
        HasRankData = hasRankData;
        RankData = rankData;
        CareerData = careerData ?? new CareerStatisticsData();
        CareerData.EnsureInitialized();
    }

    public static OpenWorldTrainerProfileSnapshot CaptureLocal()
    {
        var ranked = RankedManager.Instance;
        bool hasRank = ranked != null && RankedSystemConfig.Instance != null;
        PlayerRankData rank = hasRank ? ranked.GetPlayerRankData() : default;
        var career = PlayerStatisticsService.Instance.CareerData;
        return new OpenWorldTrainerProfileSnapshot(hasRank, rank, career);
    }

    public static byte[] Encode(OpenWorldTrainerProfileSnapshot snapshot)
    {
        if (snapshot == null)
        {
            return EncodeInternal(false, default, new CareerStatisticsData(), 0);
        }

        int[] matchCaps = { MaxRecentMatches, 25, 10, 5, 0 };
        byte[] encoded = null;
        for (int i = 0; i < matchCaps.Length; i++)
        {
            encoded = EncodeInternal(snapshot.HasRankData, snapshot.RankData, snapshot.CareerData, matchCaps[i]);
            if (encoded.Length <= MaxCompressedBytes)
            {
                return encoded;
            }
        }

        return encoded ?? Array.Empty<byte>();
    }

    private static byte[] EncodeInternal(bool hasRank, PlayerRankData rank, CareerStatisticsData career, int maxMatches)
    {
        career ??= new CareerStatisticsData();
        career.EnsureInitialized();

        using (var compressedStream = new MemoryStream())
        {
            using (var gzip = new GZipStream(compressedStream, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            using (var writer = new BinaryWriter(gzip, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(FormatVersion);

                // Rank
                writer.Write(hasRank);
                if (hasRank)
                {
                    writer.Write(rank.currentRankIndex);
                    writer.Write(rank.currentClass);
                    writer.Write(rank.currentDiamonds);
                    writer.Write(rank.totalWins);
                    writer.Write(rank.totalLosses);
                }

                // Streaks
                writer.Write(career.currentWinStreak);
                writer.Write(career.bestWinStreak);
                writer.Write(career.matchmakingCurrentWinStreak);
                writer.Write(career.matchmakingBestWinStreak);

                // Slices
                int sliceCount = Math.Min(career.slices.Count, MaxSlices);
                writer.Write(sliceCount);
                for (int i = 0; i < sliceCount; i++)
                {
                    WriteSlice(writer, career.slices[i]);
                }

                // Recent matches
                int matchCount = Math.Min(career.recentMatches.Count, Math.Max(0, maxMatches));
                writer.Write(matchCount);
                for (int i = 0; i < matchCount; i++)
                {
                    WriteMatch(writer, career.recentMatches[i]);
                }
            }

            return compressedStream.ToArray();
        }
    }

    public static bool TryDecode(byte[] compressedData, out OpenWorldTrainerProfileSnapshot snapshot)
    {
        snapshot = null;
        if (compressedData == null || compressedData.Length == 0 || compressedData.Length > MaxCompressedBytes)
        {
            return false;
        }

        try
        {
            using (var input = new MemoryStream(compressedData))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var decompressed = new MemoryStream())
            {
                byte[] buffer = new byte[4096];
                int totalRead = 0;
                int read;
                while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                {
                    totalRead += read;
                    if (totalRead > MaxDecompressedBytes)
                    {
                        return false;
                    }
                    decompressed.Write(buffer, 0, read);
                }

                decompressed.Position = 0;
                using (var reader = new BinaryReader(decompressed, Encoding.UTF8, leaveOpen: false))
                {
                    byte version = reader.ReadByte();
                    if (version != FormatVersion)
                    {
                        return false;
                    }

                    bool hasRank = reader.ReadBoolean();
                    PlayerRankData rank = default;
                    if (hasRank)
                    {
                        byte rankIndex = reader.ReadByte();
                        byte classIndex = reader.ReadByte();
                        ushort diamonds = reader.ReadUInt16();
                        ushort wins = reader.ReadUInt16();
                        ushort losses = reader.ReadUInt16();
                        rank = new PlayerRankData(rankIndex, classIndex, diamonds, wins, losses);
                    }

                    var career = new CareerStatisticsData
                    {
                        currentWinStreak = reader.ReadInt32(),
                        bestWinStreak = reader.ReadInt32(),
                        matchmakingCurrentWinStreak = reader.ReadInt32(),
                        matchmakingBestWinStreak = reader.ReadInt32(),
                        slices = new List<CareerStatSlice>(),
                        recentMatches = new List<MatchHistoryEntry>()
                    };

                    int sliceCount = reader.ReadInt32();
                    if (sliceCount < 0 || sliceCount > MaxSlices) return false;
                    career.slices.Capacity = sliceCount;
                    for (int i = 0; i < sliceCount; i++)
                    {
                        career.slices.Add(ReadSlice(reader));
                    }

                    int matchCount = reader.ReadInt32();
                    if (matchCount < 0 || matchCount > MaxRecentMatches) return false;
                    career.recentMatches.Capacity = matchCount;
                    for (int i = 0; i < matchCount; i++)
                    {
                        career.recentMatches.Add(ReadMatch(reader));
                    }

                    career.EnsureInitialized();
                    snapshot = new OpenWorldTrainerProfileSnapshot(hasRank, rank, career);
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[OpenWorldProfile] Failed to decode profile snapshot: {ex.Message}");
            snapshot = null;
            return false;
        }
    }

    private static void WriteSlice(BinaryWriter writer, CareerStatSlice slice)
    {
        if (slice == null)
        {
            slice = new CareerStatSlice();
        }

        var bucket = slice.stats ?? new StatBucket();
        writer.Write((byte)slice.lobbyKind);
        writer.Write((byte)slice.modeKind);
        writer.Write(slice.hasBots);
        WriteBoundedString(writer, slice.mapName);
        WriteBoundedString(writer, slice.pokemonName);
        writer.Write((byte)slice.pokemonClass);

        writer.Write(bucket.matchesPlayed);
        writer.Write(bucket.wins);
        writer.Write(bucket.losses);
        writer.Write(bucket.draws);
        writer.Write(bucket.mvpCount);
        writer.Write(bucket.totalMatchDurationSeconds);
        writer.Write(bucket.totalBattleScore);
        writer.Write(bucket.kills);
        writer.Write(bucket.deaths);
        writer.Write(bucket.assists);
        writer.Write(bucket.pointsScored);
        writer.Write(bucket.damageDealtToPlayers);
        writer.Write(bucket.damageTakenFromPlayers);
        writer.Write(bucket.healingDone);
        writer.Write(bucket.volleyballPointsScored);
        writer.Write(bucket.raceLapsCompleted);
        writer.Write(bucket.raceItemBoxesCollected);
        writer.Write(bucket.raceEnergyPickups);
        writer.Write(bucket.raceDashPadsUsed);
        writer.Write(bucket.distanceTraveledMeters);
    }

    private static CareerStatSlice ReadSlice(BinaryReader reader)
    {
        var slice = new CareerStatSlice
        {
            lobbyKind = (MatchLobbyKind)reader.ReadByte(),
            modeKind = (MatchModeKind)reader.ReadByte(),
            hasBots = reader.ReadBoolean(),
            mapName = ReadBoundedString(reader),
            pokemonName = ReadBoundedString(reader),
            pokemonClass = (PokemonClass)reader.ReadByte(),
            stats = new StatBucket
            {
                matchesPlayed = reader.ReadInt32(),
                wins = reader.ReadInt32(),
                losses = reader.ReadInt32(),
                draws = reader.ReadInt32(),
                mvpCount = reader.ReadInt32(),
                totalMatchDurationSeconds = reader.ReadInt64(),
                totalBattleScore = reader.ReadInt64(),
                kills = reader.ReadInt64(),
                deaths = reader.ReadInt64(),
                assists = reader.ReadInt64(),
                pointsScored = reader.ReadInt64(),
                damageDealtToPlayers = reader.ReadInt64(),
                damageTakenFromPlayers = reader.ReadInt64(),
                healingDone = reader.ReadInt64(),
                volleyballPointsScored = reader.ReadInt64(),
                raceLapsCompleted = reader.ReadInt64(),
                raceItemBoxesCollected = reader.ReadInt64(),
                raceEnergyPickups = reader.ReadInt64(),
                raceDashPadsUsed = reader.ReadInt64(),
                distanceTraveledMeters = reader.ReadInt64()
            }
        };
        return slice;
    }

    private static void WriteMatch(BinaryWriter writer, MatchHistoryEntry entry)
    {
        entry ??= new MatchHistoryEntry();
        var ctx = entry.context;

        WriteBoundedString(writer, ctx.matchId);
        writer.Write(ctx.timestampUtcSeconds);
        WriteBoundedString(writer, ctx.mapName);
        WriteBoundedString(writer, ctx.mapSceneName);
        writer.Write((byte)ctx.modeKind);
        writer.Write((byte)ctx.lobbyKind);
        writer.Write(ctx.hasBots);
        writer.Write(ctx.botCount);
        writer.Write(ctx.humanCount);
        writer.Write(ctx.matchDurationSeconds);
        writer.Write(ctx.surrendered);
        writer.Write((byte)ctx.winningTeam);
        writer.Write(ctx.blueTeamScore);
        writer.Write(ctx.orangeTeamScore);

        WritePlayerSummary(writer, entry.localPlayer);

        var participants = entry.participants;
        int participantCount = participants != null ? Math.Min(participants.Length, MaxParticipantsPerMatch) : 0;
        writer.Write((byte)participantCount);
        for (int i = 0; i < participantCount; i++)
        {
            WritePlayerSummary(writer, participants[i]);
        }
    }

    private static MatchHistoryEntry ReadMatch(BinaryReader reader)
    {
        var ctx = new MatchContext
        {
            matchId = ReadBoundedString(reader),
            timestampUtcSeconds = reader.ReadInt64(),
            mapName = ReadBoundedString(reader),
            mapSceneName = ReadBoundedString(reader),
            modeKind = (MatchModeKind)reader.ReadByte(),
            lobbyKind = (MatchLobbyKind)reader.ReadByte(),
            hasBots = reader.ReadBoolean(),
            botCount = reader.ReadInt32(),
            humanCount = reader.ReadInt32(),
            matchDurationSeconds = reader.ReadSingle(),
            surrendered = reader.ReadBoolean(),
            winningTeam = (Team)reader.ReadByte(),
            blueTeamScore = reader.ReadInt32(),
            orangeTeamScore = reader.ReadInt32()
        };

        var localPlayer = ReadPlayerSummary(reader);

        int participantCount = reader.ReadByte();
        if (participantCount > MaxParticipantsPerMatch)
        {
            throw new InvalidDataException("Participant count exceeded limit.");
        }

        var participants = participantCount > 0 ? new PlayerMatchSummary[participantCount] : Array.Empty<PlayerMatchSummary>();
        for (int i = 0; i < participantCount; i++)
        {
            participants[i] = ReadPlayerSummary(reader);
        }

        return new MatchHistoryEntry
        {
            context = ctx,
            localPlayer = localPlayer,
            participants = participants
        };
    }

    private static void WritePlayerSummary(BinaryWriter writer, in PlayerMatchSummary p)
    {
        WriteBoundedString(writer, p.playerId);
        WriteBoundedString(writer, p.playerName);
        writer.Write(p.isBot);
        writer.Write((byte)p.team);

        writer.Write(p.pokemonId);
        WriteBoundedString(writer, p.pokemonName);
        writer.Write((byte)p.pokemonClass);

        writer.Write((int)p.moveA);
        writer.Write((int)p.moveB);
        writer.Write((int)p.uniteMove);
        writer.Write(p.moveAUpgraded);
        writer.Write(p.moveBUpgraded);
        writer.Write(p.uniteMoveUpgraded);
        writer.Write((int)p.battleItem);

        writer.Write((byte)p.outcome);
        writer.Write(p.placement);
        writer.Write(p.isMvp);
        writer.Write(p.battleScore);

        var s = p.stats;
        writer.Write(s.kills);
        writer.Write(s.deaths);
        writer.Write(s.assists);
        writer.Write(s.pointsScored);
        writer.Write(s.damageDealtToPlayers);
        writer.Write(s.damageTakenFromPlayers);
        writer.Write(s.healingDone);
        writer.Write(s.finalLevel);
        writer.Write(s.volleyballPointsScored);
        writer.Write(s.raceLapsCompleted);
        writer.Write(s.raceItemBoxesCollected);
        writer.Write(s.raceEnergyPickups);
        writer.Write(s.raceDashPadsUsed);
        writer.Write(s.raceFinishTimeMs);
        writer.Write(s.racePlacement);
        writer.Write(s.royalePlacement);
        writer.Write(s.distanceTraveledMeters);
        writer.Write(s.hindrancesInflicted);
        writer.Write(s.hindrancesSuffered);
    }

    private static PlayerMatchSummary ReadPlayerSummary(BinaryReader reader)
    {
        var summary = new PlayerMatchSummary
        {
            playerId = ReadBoundedString(reader),
            playerName = ReadBoundedString(reader),
            isBot = reader.ReadBoolean(),
            team = (Team)reader.ReadByte(),
            pokemonId = reader.ReadInt16(),
            pokemonName = ReadBoundedString(reader),
            pokemonClass = (PokemonClass)reader.ReadByte(),
            moveA = (AvailableMoves)reader.ReadInt32(),
            moveB = (AvailableMoves)reader.ReadInt32(),
            uniteMove = (AvailableMoves)reader.ReadInt32(),
            moveAUpgraded = reader.ReadBoolean(),
            moveBUpgraded = reader.ReadBoolean(),
            uniteMoveUpgraded = reader.ReadBoolean(),
            battleItem = (AvailableBattleItems)reader.ReadInt32(),
            heldItems = Array.Empty<AvailableHeldItems>(),
            outcome = (MatchOutcome)reader.ReadByte(),
            placement = reader.ReadInt32(),
            isMvp = reader.ReadBoolean(),
            battleScore = reader.ReadInt32(),
            stats = new ExtendedPlayerMatchStats
            {
                kills = reader.ReadInt32(),
                deaths = reader.ReadInt32(),
                assists = reader.ReadInt32(),
                pointsScored = reader.ReadInt32(),
                damageDealtToPlayers = reader.ReadInt32(),
                damageTakenFromPlayers = reader.ReadInt32(),
                healingDone = reader.ReadInt32(),
                finalLevel = reader.ReadInt32(),
                volleyballPointsScored = reader.ReadInt32(),
                raceLapsCompleted = reader.ReadInt32(),
                raceItemBoxesCollected = reader.ReadInt32(),
                raceEnergyPickups = reader.ReadInt32(),
                raceDashPadsUsed = reader.ReadInt32(),
                raceFinishTimeMs = reader.ReadInt32(),
                racePlacement = reader.ReadInt32(),
                royalePlacement = reader.ReadInt32(),
                distanceTraveledMeters = reader.ReadInt32(),
                hindrancesInflicted = reader.ReadInt32(),
                hindrancesSuffered = reader.ReadInt32()
            }
        };
        return summary;
    }

    private static void WriteBoundedString(BinaryWriter writer, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            writer.Write(string.Empty);
            return;
        }

        writer.Write(value.Length > MaxStringLength ? value.Substring(0, MaxStringLength) : value);
    }

    private static string ReadBoundedString(BinaryReader reader)
    {
        string value = reader.ReadString();
        if (value == null) return string.Empty;
        return value.Length > MaxStringLength ? value.Substring(0, MaxStringLength) : value;
    }
}
