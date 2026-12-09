using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// On-demand, server-routed profile snapshot synchronizer for roaming trainers in the Open World Lobby.
/// Transfers a trainer's rank and career/match statistics only when another player opens their profile.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(OpenWorldTrainerAvatar))]
public sealed class OpenWorldTrainerProfileSync : NetworkBehaviour
{
    private const int MaxChunkBytes = 900;
    private const int MaxChunks = (OpenWorldTrainerProfileSnapshot.MaxCompressedBytes + MaxChunkBytes - 1) / MaxChunkBytes;
    private const float RequestTimeoutSeconds = 8f;
    private const float ClientCacheDurationSeconds = 15f;
    private const float ServerMinRequestIntervalSeconds = 0.75f;
    private const float ServerRelayTtlSeconds = 12f;

    private struct ProfileChunk : INetworkSerializable
    {
        public uint RequestId;
        public ushort ChunkIndex;
        public ushort TotalChunks;
        public byte[] Data;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref RequestId);
            serializer.SerializeValue(ref ChunkIndex);
            serializer.SerializeValue(ref TotalChunks);

            ushort length = serializer.IsWriter ? (ushort)(Data != null ? Math.Min(Data.Length, MaxChunkBytes) : 0) : (ushort)0;
            serializer.SerializeValue(ref length);

            if (serializer.IsReader)
            {
                if (length > MaxChunkBytes)
                {
                    length = 0;
                    Data = Array.Empty<byte>();
                    return;
                }
                Data = length > 0 ? new byte[length] : Array.Empty<byte>();
            }

            if (length > 0 && Data != null)
            {
                for (int i = 0; i < length; i++)
                {
                    byte b = Data[i];
                    serializer.SerializeValue(ref b);
                    Data[i] = b;
                }
            }
        }
    }

    private sealed class PendingClientRequest
    {
        public uint RequestId;
        public float Deadline;
        public Action<OpenWorldTrainerProfileSnapshot> OnSuccess;
        public Action<string> OnError;
        public ushort TotalChunks;
        public byte[][] Chunks;
        public int ReceivedCount;
    }

    private struct ServerRelayEntry
    {
        public uint RequestId;
        public ulong RequesterClientId;
        public float ExpiresAt;
        public ushort ExpectedChunks;
        public int ForwardedChunks;
    }

    private readonly struct RelayKey : IEquatable<RelayKey>
    {
        public readonly ulong RequesterClientId;
        public readonly uint RequestId;

        public RelayKey(ulong requesterClientId, uint requestId)
        {
            RequesterClientId = requesterClientId;
            RequestId = requestId;
        }

        public bool Equals(RelayKey other) => RequesterClientId == other.RequesterClientId && RequestId == other.RequestId;
        public override bool Equals(object obj) => obj is RelayKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(RequesterClientId, RequestId);
    }

    private uint nextRequestId = 1;
    private PendingClientRequest activeRequest;
    private OpenWorldTrainerProfileSnapshot cachedSnapshot;
    private float cachedAt = float.NegativeInfinity;

    // Server-side validation state
    private readonly Dictionary<ulong, float> serverLastRequestByClient = new Dictionary<ulong, float>();
    private readonly Dictionary<RelayKey, ServerRelayEntry> serverActiveRelays = new Dictionary<RelayKey, ServerRelayEntry>();
    private readonly List<RelayKey> expiredRelayKeys = new List<RelayKey>();

    public override void OnNetworkDespawn()
    {
        FailActiveRequest("This trainer left the city.");
        cachedSnapshot = null;
        cachedAt = float.NegativeInfinity;
        serverLastRequestByClient.Clear();
        serverActiveRelays.Clear();
        base.OnNetworkDespawn();
    }

    private void OnDisable()
    {
        FailActiveRequest("Profile request cancelled.");
    }

    private void Update()
    {
        if (activeRequest != null && Time.unscaledTime >= activeRequest.Deadline)
        {
            FailActiveRequest("Profile request timed out. Try again.");
        }

        if (IsServer && serverActiveRelays.Count > 0)
        {
            float now = Time.unscaledTime;
            expiredRelayKeys.Clear();
            foreach (var kv in serverActiveRelays)
            {
                if (now >= kv.Value.ExpiresAt)
                {
                    expiredRelayKeys.Add(kv.Key);
                }
            }
            for (int i = 0; i < expiredRelayKeys.Count; i++)
            {
                serverActiveRelays.Remove(expiredRelayKeys[i]);
            }
        }
    }

    public void RequestProfile(
        Action<OpenWorldTrainerProfileSnapshot> onSuccess,
        Action<string> onError,
        bool forceRefresh = false)
    {
        if (!IsSpawned || !IsClient || NetworkManager == null || !NetworkManager.IsListening)
        {
            onError?.Invoke("Not connected to the city.");
            return;
        }

        if (IsOwner)
        {
            var local = OpenWorldTrainerProfileSnapshot.CaptureLocal();
            cachedSnapshot = local;
            cachedAt = Time.unscaledTime;
            onSuccess?.Invoke(local);
            return;
        }

        if (!forceRefresh && cachedSnapshot != null && (Time.unscaledTime - cachedAt) <= ClientCacheDurationSeconds)
        {
            onSuccess?.Invoke(cachedSnapshot);
            return;
        }

        CancelPendingRequest();

        uint requestId = nextRequestId++;
        if (nextRequestId == 0) nextRequestId = 1;

        activeRequest = new PendingClientRequest
        {
            RequestId = requestId,
            Deadline = Time.unscaledTime + RequestTimeoutSeconds,
            OnSuccess = onSuccess,
            OnError = onError
        };

        RequestProfileServerRpc(requestId);
    }

    public void CancelPendingRequest()
    {
        activeRequest = null;
    }

    private void FailActiveRequest(string message)
    {
        if (activeRequest == null) return;
        var callback = activeRequest.OnError;
        activeRequest = null;
        callback?.Invoke(message);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestProfileServerRpc(uint requestId, RpcParams rpcParams = default)
    {
        if (!IsSpawned || requestId == 0) return;
        ulong requesterClientId = rpcParams.Receive.SenderClientId;

        if (!NetworkManager.ConnectedClients.ContainsKey(requesterClientId)) return;
        if (!NetworkManager.ConnectedClients.ContainsKey(OwnerClientId))
        {
            DeliverProfileFailedClientRpc(requestId, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            return;
        }

        float now = Time.unscaledTime;
        if (serverLastRequestByClient.TryGetValue(requesterClientId, out float lastAt) &&
            (now - lastAt) < ServerMinRequestIntervalSeconds)
        {
            DeliverProfileFailedClientRpc(requestId, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            return;
        }
        serverLastRequestByClient[requesterClientId] = now;

        // If the server itself owns this avatar, capture and stream directly to requester
        if (OwnerClientId == NetworkManager.LocalClientId)
        {
            SendLocalSnapshotToRequesterFromServer(requestId, requesterClientId);
            return;
        }

        var relayKey = new RelayKey(requesterClientId, requestId);
        serverActiveRelays[relayKey] = new ServerRelayEntry
        {
            RequestId = requestId,
            RequesterClientId = requesterClientId,
            ExpiresAt = now + ServerRelayTtlSeconds,
            ExpectedChunks = 0,
            ForwardedChunks = 0
        };

        GatherProfileOwnerRpc(requestId, requesterClientId);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
    private void GatherProfileOwnerRpc(uint requestId, ulong requesterClientId)
    {
        if (!IsSpawned || !IsOwner) return;

        var snapshot = OpenWorldTrainerProfileSnapshot.CaptureLocal();
        byte[] encoded = OpenWorldTrainerProfileSnapshot.Encode(snapshot);
        if (encoded == null || encoded.Length == 0 || encoded.Length > OpenWorldTrainerProfileSnapshot.MaxCompressedBytes)
        {
            SendProfileChunkServerRpc(requesterClientId, new ProfileChunk
            {
                RequestId = requestId,
                ChunkIndex = 0,
                TotalChunks = 0,
                Data = Array.Empty<byte>()
            });
            return;
        }

        int totalChunks = (encoded.Length + MaxChunkBytes - 1) / MaxChunkBytes;
        if (totalChunks > MaxChunks)
        {
            SendProfileChunkServerRpc(requesterClientId, new ProfileChunk
            {
                RequestId = requestId,
                ChunkIndex = 0,
                TotalChunks = 0,
                Data = Array.Empty<byte>()
            });
            return;
        }

        for (int i = 0; i < totalChunks; i++)
        {
            int offset = i * MaxChunkBytes;
            int length = Math.Min(MaxChunkBytes, encoded.Length - offset);
            byte[] slice = new byte[length];
            Buffer.BlockCopy(encoded, offset, slice, 0, length);

            SendProfileChunkServerRpc(requesterClientId, new ProfileChunk
            {
                RequestId = requestId,
                ChunkIndex = (ushort)i,
                TotalChunks = (ushort)totalChunks,
                Data = slice
            });
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SendProfileChunkServerRpc(ulong requesterClientId, ProfileChunk chunk)
    {
        if (!IsSpawned) return;

        var relayKey = new RelayKey(requesterClientId, chunk.RequestId);
        if (!serverActiveRelays.TryGetValue(relayKey, out var relay)) return;
        if (relay.RequestId != chunk.RequestId || relay.RequesterClientId != requesterClientId) return;

        if (!NetworkManager.ConnectedClients.ContainsKey(requesterClientId))
        {
            serverActiveRelays.Remove(relayKey);
            return;
        }

        if (chunk.TotalChunks == 0 || chunk.TotalChunks > MaxChunks || chunk.ChunkIndex >= chunk.TotalChunks)
        {
            serverActiveRelays.Remove(relayKey);
            DeliverProfileFailedClientRpc(chunk.RequestId, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            return;
        }

        if (relay.ExpectedChunks == 0)
        {
            relay.ExpectedChunks = chunk.TotalChunks;
        }
        else if (relay.ExpectedChunks != chunk.TotalChunks)
        {
            serverActiveRelays.Remove(relayKey);
            DeliverProfileFailedClientRpc(chunk.RequestId, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            return;
        }

        relay.ForwardedChunks++;
        if (relay.ForwardedChunks >= relay.ExpectedChunks)
        {
            serverActiveRelays.Remove(relayKey);
        }
        else
        {
            serverActiveRelays[relayKey] = relay;
        }

        if (requesterClientId == NetworkManager.LocalClientId)
        {
            HandleIncomingChunk(chunk);
        }
        else
        {
            DeliverProfileChunkClientRpc(chunk, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
        }
    }

    private void SendLocalSnapshotToRequesterFromServer(uint requestId, ulong requesterClientId)
    {
        var snapshot = OpenWorldTrainerProfileSnapshot.CaptureLocal();
        byte[] encoded = OpenWorldTrainerProfileSnapshot.Encode(snapshot);
        if (encoded == null || encoded.Length == 0 || encoded.Length > OpenWorldTrainerProfileSnapshot.MaxCompressedBytes)
        {
            DeliverProfileFailedClientRpc(requestId, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            return;
        }

        int totalChunks = (encoded.Length + MaxChunkBytes - 1) / MaxChunkBytes;
        if (totalChunks > MaxChunks)
        {
            DeliverProfileFailedClientRpc(requestId, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            return;
        }

        for (int i = 0; i < totalChunks; i++)
        {
            int offset = i * MaxChunkBytes;
            int length = Math.Min(MaxChunkBytes, encoded.Length - offset);
            byte[] slice = new byte[length];
            Buffer.BlockCopy(encoded, offset, slice, 0, length);

            var chunk = new ProfileChunk
            {
                RequestId = requestId,
                ChunkIndex = (ushort)i,
                TotalChunks = (ushort)totalChunks,
                Data = slice
            };

            if (requesterClientId == NetworkManager.LocalClientId)
            {
                HandleIncomingChunk(chunk);
            }
            else
            {
                DeliverProfileChunkClientRpc(chunk, RpcTarget.Single(requesterClientId, RpcTargetUse.Temp));
            }
        }
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void DeliverProfileChunkClientRpc(ProfileChunk chunk, RpcParams rpcParams = default)
    {
        HandleIncomingChunk(chunk);
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void DeliverProfileFailedClientRpc(uint requestId, RpcParams rpcParams = default)
    {
        if (activeRequest == null || activeRequest.RequestId != requestId) return;
        FailActiveRequest("Could not load trainer profile. Try again.");
    }

    private void HandleIncomingChunk(ProfileChunk chunk)
    {
        if (activeRequest == null || activeRequest.RequestId != chunk.RequestId) return;

        if (chunk.TotalChunks == 0 || chunk.TotalChunks > MaxChunks || chunk.ChunkIndex >= chunk.TotalChunks)
        {
            FailActiveRequest("Could not load trainer profile.");
            return;
        }

        if (activeRequest.Chunks == null)
        {
            activeRequest.TotalChunks = chunk.TotalChunks;
            activeRequest.Chunks = new byte[chunk.TotalChunks][];
        }
        else if (activeRequest.TotalChunks != chunk.TotalChunks)
        {
            FailActiveRequest("Could not load trainer profile.");
            return;
        }

        if (activeRequest.Chunks[chunk.ChunkIndex] == null)
        {
            activeRequest.Chunks[chunk.ChunkIndex] = chunk.Data ?? Array.Empty<byte>();
            activeRequest.ReceivedCount++;
        }

        if (activeRequest.ReceivedCount < activeRequest.TotalChunks) return;

        int totalSize = 0;
        for (int i = 0; i < activeRequest.TotalChunks; i++)
        {
            totalSize += activeRequest.Chunks[i] != null ? activeRequest.Chunks[i].Length : 0;
        }

        if (totalSize <= 0 || totalSize > OpenWorldTrainerProfileSnapshot.MaxCompressedBytes)
        {
            FailActiveRequest("Could not load trainer profile.");
            return;
        }

        byte[] assembled = new byte[totalSize];
        int cursor = 0;
        for (int i = 0; i < activeRequest.TotalChunks; i++)
        {
            var part = activeRequest.Chunks[i];
            if (part != null && part.Length > 0)
            {
                Buffer.BlockCopy(part, 0, assembled, cursor, part.Length);
                cursor += part.Length;
            }
        }

        if (!OpenWorldTrainerProfileSnapshot.TryDecode(assembled, out var snapshot))
        {
            FailActiveRequest("Could not load trainer profile.");
            return;
        }

        cachedSnapshot = snapshot;
        cachedAt = Time.unscaledTime;

        var successCallback = activeRequest.OnSuccess;
        activeRequest = null;
        successCallback?.Invoke(snapshot);
    }
}
