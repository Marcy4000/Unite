using JSAM;
using Unity.Netcode;
using UnityEngine;

public enum BerryType : byte
{
    HealBerry,
    SpeedBerry
}

public class MapBerry : NetworkBehaviour
{
    [SerializeField] private GameObject berryModel;
    [SerializeField] private BerryType berryType;
    [SerializeField] private Vision vision;

    [Space]

    [SerializeField] private float firstSpawnTime = 600f;
    [SerializeField] private float respawnCooldown;
    [SerializeField] private float despawnTime;

    private float timer;
    private bool spawnedFirstTime = false;

    private NetworkVariable<bool> isCollected = new NetworkVariable<bool>(false);

    private int healAmount = 1500;
    private StatChange speedBoost = new StatChange(30, Stat.Speed, 3f, true, true, true, 0);

    public override void OnNetworkSpawn()
    {
        isCollected.OnValueChanged += OnIsCollectedChanged;
        vision.IsVisiblyEligible = true;
        if (IsServer)
        {
            isCollected.Value = true;
        }
    }

    private void OnIsCollectedChanged(bool previousValue, bool newValue)
    {
        berryModel.SetActive(!newValue);

        if (IsServer && newValue)
        {
            timer = respawnCooldown;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer || isCollected.Value) return;

        if (other.TryGetComponent(out PlayerManager player))
        {
            switch (berryType)
            {
                case BerryType.HealBerry:
                    if (player.Pokemon.IsHPFull()) return;

                    player.Pokemon.HealEnvironmentRPC(healAmount);
                    break;
                case BerryType.SpeedBerry:
                    player.Pokemon.AddStatChange(speedBoost);
                    break;
                default:
                    break;
            }
            PlayBerrySound(player);
            Unite.Statistics.MatchStatisticsHooks.RecordBerryEaten(player, berryType);
            isCollected.Value = true;
        }
    }

    private void PlayBerrySound(PlayerManager player)
    {
        DefaultAudioSounds sound = berryType switch
        {
            BerryType.HealBerry => DefaultAudioSounds.Play_UI_InGame_Fruit_Hp,
            BerryType.SpeedBerry => DefaultAudioSounds.Play_UI_InGame_Fruit_Speed,
            _ => DefaultAudioSounds.Play_UI_InGame_Fruit_Hp
        };

        // Play the sound only to the player who collected the berry
        SpatialAudioManager.Instance.PlaySpatialSound(sound, player.transform.position, player.CurrentTeam.Team, AudioAudibility.Everyone);
    }

    private void Update()
    {
        if (!IsServer)
        {
            return;
        }

        if (despawnTime > 0f && GameManager.Instance.GameTime >= despawnTime)
        {
            respawnCooldown = Mathf.Infinity;
            return;
        }

        if (GameManager.Instance.GameTime >= firstSpawnTime && firstSpawnTime != Mathf.NegativeInfinity)
        {
            isCollected.Value = false;
            spawnedFirstTime = true;
            firstSpawnTime = Mathf.NegativeInfinity;
        }

        if (!spawnedFirstTime || !isCollected.Value)
        {
            return;
        }

        timer -= Time.deltaTime;
        if (timer <= 0)
        {
            isCollected.Value = false;
        }
    }

    public void DespawnBerry(bool canRespawn)
    {
        if (!IsServer)
        {
            return;
        }

        isCollected.Value = true;
        if (!canRespawn)
        {
            timer = Mathf.Infinity;
        }
    }
}
