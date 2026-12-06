using System;
using System.Collections.Generic;
using UnityEngine;

public enum PartyCartDifficulty
{
    Rookie = 0,
    Pro = 1,
    Master = 2
}

public enum PartyCartStatType
{
    Speed = 0,
    Handling = 1,
    Accuracy = 2
}

public struct PartyCartRaceReward
{
    public int PlacementCoins;
    public int DriftCoins;
    public int CombatCoins;
    public int CleanCoins;
    public float DifficultyMultiplier;
    public int TotalCoins;
    public int NewBalance;
    public string BreakdownText;
}

/// <summary>
/// Persistent coin wallet, vehicle unlocks, 5-box stat upgrades, and AI difficulty settings.
/// Saved as JSON in PlayerPrefs following the same pattern as PartyCartGameSettings.
/// </summary>
public static class PartyCartEconomy
{
    private const string PrefsKey = "PartyCart.Economy.v1";

    public const int PricePotHead = 0;
    public const int PriceRobberCar = 450;
    public const int PriceCardboardMask = 800;

    public const int UpgradeToBox4Cost = 220;
    public const int UpgradeToBox5Cost = 380;

    // Physics bonus per upgraded box (+1 box = +20% visual bar)
    public const float SpeedPerUpgradeBox = 4.0f;
    public const float TurnSpeedPerUpgradeBox = 14f;
    public const float GripPerUpgradeBox = 1.4f;

    [Serializable]
    public sealed class VehicleUpgradeData
    {
        public string id;
        public int speedUpgrades;
        public int handlingUpgrades;
        public int accuracyUpgrades;
    }

    [Serializable]
    public sealed class EquippedCosmeticData
    {
        public string id;
        public string cosmeticId;
        public string topperId;
        public string underglowId;
        public string trailId;
    }

    [Serializable]
    private sealed class SaveData
    {
        public int coins = 0;
        public int difficulty = (int)PartyCartDifficulty.Pro;
        public List<string> unlockedIds = new List<string> { PartyCartCharacterVehicleApplier.IdPotHead };
        public List<VehicleUpgradeData> upgrades = new List<VehicleUpgradeData>();
        public List<string> unlockedCosmetics = new List<string>();
        public List<string> unlockedToppers = new List<string>();
        public List<string> unlockedUnderglows = new List<string>();
        public List<string> unlockedTrails = new List<string>();
        public List<EquippedCosmeticData> equippedCosmetics = new List<EquippedCosmeticData>();
    }

    private static SaveData data;
    public static event Action EconomyChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        data = null;
        EconomyChanged = null;
    }

    public static void Initialize()
    {
        if (data != null) return;
        if (PlayerPrefs.HasKey(PrefsKey))
        {
            try
            {
                data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(PrefsKey));
            }
            catch (Exception)
            {
                data = null;
            }
        }
        if (data == null) data = new SaveData();
        Sanitize();
    }

    private static void Sanitize()
    {
        if (data.coins < 0) data.coins = 0;
        data.difficulty = Mathf.Clamp(data.difficulty, 0, 2);
        if (data.unlockedIds == null) data.unlockedIds = new List<string>();
        if (!ContainsId(data.unlockedIds, PartyCartCharacterVehicleApplier.IdPotHead))
            data.unlockedIds.Add(PartyCartCharacterVehicleApplier.IdPotHead);
        if (data.upgrades == null) data.upgrades = new List<VehicleUpgradeData>();
        if (data.unlockedCosmetics == null) data.unlockedCosmetics = new List<string>();
        if (data.unlockedToppers == null) data.unlockedToppers = new List<string>();
        if (data.unlockedUnderglows == null) data.unlockedUnderglows = new List<string>();
        if (data.unlockedTrails == null) data.unlockedTrails = new List<string>();
        if (data.equippedCosmetics == null) data.equippedCosmetics = new List<EquippedCosmeticData>();
    }

    public static void Save()
    {
        Initialize();
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        EconomyChanged?.Invoke();
    }

    public static int Coins
    {
        get { Initialize(); return data.coins; }
    }

    public static PartyCartDifficulty Difficulty
    {
        get { Initialize(); return (PartyCartDifficulty)Mathf.Clamp(data.difficulty, 0, 2); }
        set
        {
            Initialize();
            int clamped = Mathf.Clamp((int)value, 0, 2);
            if (data.difficulty != clamped)
            {
                data.difficulty = clamped;
                Save();
            }
        }
    }

    public static string GetDifficultyName(PartyCartDifficulty diff)
    {
        switch (diff)
        {
            case PartyCartDifficulty.Rookie: return "ROOKIE";
            case PartyCartDifficulty.Master: return "MASTER";
            default: return "PRO";
        }
    }

    public static float GetDifficultyCoinMultiplier(PartyCartDifficulty diff)
    {
        switch (diff)
        {
            case PartyCartDifficulty.Rookie: return 1.0f;
            case PartyCartDifficulty.Master: return 1.75f;
            default: return 1.35f;
        }
    }

    public static string GetDifficultyDescription(PartyCartDifficulty diff)
    {
        switch (diff)
        {
            case PartyCartDifficulty.Rookie: return "RELAXED AI PACE  •  1.0x COIN REWARD";
            case PartyCartDifficulty.Master: return "FIERCE RIVAL AI  •  1.75x COIN REWARD";
            default: return "BALANCED ARCADE AI  •  1.35x COIN REWARD";
        }
    }

    public static int GetUnlockPrice(PartyCartCharacterOption character)
    {
        if (character == null || string.IsNullOrWhiteSpace(character.id)) return 0;
        if (character.unlockPrice > 0) return character.unlockPrice;
        if (string.Equals(character.id, PartyCartCharacterVehicleApplier.IdRobberCar, StringComparison.OrdinalIgnoreCase))
            return PriceRobberCar;
        if (string.Equals(character.id, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase))
            return PriceCardboardMask;
        return PricePotHead;
    }

    public static bool IsUnlocked(PartyCartCharacterOption character)
    {
        if (character == null) return false;
        return IsUnlocked(character.id);
    }

    public static bool IsUnlocked(string characterId)
    {
        Initialize();
        if (string.IsNullOrWhiteSpace(characterId)) return true;
        if (string.Equals(characterId, PartyCartCharacterVehicleApplier.IdPotHead, StringComparison.OrdinalIgnoreCase))
            return true;
        return ContainsId(data.unlockedIds, characterId);
    }

    public static bool TryUnlock(PartyCartCharacterOption character, out string message)
    {
        Initialize();
        if (character == null)
        {
            message = "No character selected.";
            return false;
        }
        if (IsUnlocked(character.id))
        {
            message = character.displayName.ToUpperInvariant() + " is already unlocked.";
            return false;
        }
        int price = GetUnlockPrice(character);
        if (data.coins < price)
        {
            int shortBy = price - data.coins;
            message = "NEED " + shortBy + " MORE COINS TO BUY " + character.displayName.ToUpperInvariant() + ".";
            return false;
        }
        data.coins -= price;
        data.unlockedIds.Add(character.id);
        Save();
        message = "UNLOCKED " + character.displayName.ToUpperInvariant() + "!";
        return true;
    }

    public static int GetBaseBoxes(PartyCartCharacterOption character, PartyCartStatType stat)
    {
        if (character == null) return 3;
        string id = character.id ?? string.Empty;
        if (string.Equals(id, PartyCartCharacterVehicleApplier.IdPotHead, StringComparison.OrdinalIgnoreCase))
        {
            // Starter balanced kart: 3/5 across all stats so every stat can be upgraded +2 times
            return 3;
        }
        if (string.Equals(id, PartyCartCharacterVehicleApplier.IdRobberCar, StringComparison.OrdinalIgnoreCase))
        {
            // Agile specialist: Speed 3/5, Handling 4/5, Accuracy 4/5
            switch (stat)
            {
                case PartyCartStatType.Speed: return 3;
                case PartyCartStatType.Handling: return 4;
                case PartyCartStatType.Accuracy: return 4;
            }
        }
        if (string.Equals(id, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase))
        {
            // High-speed specialist: Speed 4/5, Handling 3/5, Accuracy 3/5
            switch (stat)
            {
                case PartyCartStatType.Speed: return 4;
                case PartyCartStatType.Handling: return 3;
                case PartyCartStatType.Accuracy: return 3;
            }
        }

        switch (stat)
        {
            case PartyCartStatType.Speed: return Mathf.Clamp(character.SpeedBoxes, 1, 4);
            case PartyCartStatType.Handling: return Mathf.Clamp(character.HandlingBoxes, 1, 4);
            case PartyCartStatType.Accuracy: return Mathf.Clamp(character.AccuracyBoxes, 1, 4);
            default: return 3;
        }
    }

    public static int GetUpgradeLevel(string characterId, PartyCartStatType stat)
    {
        Initialize();
        if (string.IsNullOrWhiteSpace(characterId)) return 0;
        var entry = FindUpgradeData(characterId, false);
        if (entry == null) return 0;
        switch (stat)
        {
            case PartyCartStatType.Speed: return Mathf.Max(0, entry.speedUpgrades);
            case PartyCartStatType.Handling: return Mathf.Max(0, entry.handlingUpgrades);
            case PartyCartStatType.Accuracy: return Mathf.Max(0, entry.accuracyUpgrades);
            default: return 0;
        }
    }

    public static int GetTotalBoxes(PartyCartCharacterOption character, PartyCartStatType stat)
    {
        if (character == null) return 3;
        int baseBoxes = GetBaseBoxes(character, stat);
        int upgrades = GetUpgradeLevel(character.id, stat);
        return Mathf.Clamp(baseBoxes + upgrades, 1, 5);
    }

    public static bool IsStatMaxed(PartyCartCharacterOption character, PartyCartStatType stat)
    {
        return GetTotalBoxes(character, stat) >= 5;
    }

    public static int GetNextUpgradeCost(PartyCartCharacterOption character, PartyCartStatType stat)
    {
        int currentBoxes = GetTotalBoxes(character, stat);
        if (currentBoxes >= 5) return 0;
        // Upgrading to box 4 costs 220; upgrading to box 5 (MAX) costs 380
        return currentBoxes == 3 ? UpgradeToBox4Cost : UpgradeToBox5Cost;
    }

    public static bool TryUpgradeStat(PartyCartCharacterOption character, PartyCartStatType stat, out string message)
    {
        Initialize();
        if (character == null)
        {
            message = "No character selected.";
            return false;
        }
        if (!IsUnlocked(character.id))
        {
            message = "UNLOCK " + character.displayName.ToUpperInvariant() + " BEFORE UPGRADING.";
            return false;
        }
        if (IsStatMaxed(character, stat))
        {
            message = stat.ToString().ToUpperInvariant() + " IS ALREADY MAXED!";
            return false;
        }
        int cost = GetNextUpgradeCost(character, stat);
        if (data.coins < cost)
        {
            int needed = cost - data.coins;
            message = "NEED " + needed + " MORE COINS TO UPGRADE " + stat.ToString().ToUpperInvariant() + ".";
            return false;
        }

        data.coins -= cost;
        var entry = FindUpgradeData(character.id, true);
        switch (stat)
        {
            case PartyCartStatType.Speed: entry.speedUpgrades++; break;
            case PartyCartStatType.Handling: entry.handlingUpgrades++; break;
            case PartyCartStatType.Accuracy: entry.accuracyUpgrades++; break;
        }
        Save();
        int newPct = GetTotalBoxes(character, stat) * 20;
        message = stat.ToString().ToUpperInvariant() + " UPGRADED TO " + newPct + "%!";
        return true;
    }

    public static float GetEffectiveSpeed(PartyCartCharacterOption character)
    {
        float baseSpeed = character != null && character.speed > 0.01f ? character.speed : 30f;
        int upgrades = character != null ? GetUpgradeLevel(character.id, PartyCartStatType.Speed) : 0;
        return baseSpeed + upgrades * SpeedPerUpgradeBox;
    }

    public static float GetEffectiveTurnSpeed(PartyCartCharacterOption character)
    {
        float baseTurn = character != null && character.turnSpeed > 0.01f ? character.turnSpeed : 100f;
        int upgrades = character != null ? GetUpgradeLevel(character.id, PartyCartStatType.Handling) : 0;
        return baseTurn + upgrades * TurnSpeedPerUpgradeBox;
    }

    public static float GetEffectiveGrip(PartyCartCharacterOption character)
    {
        float baseGrip = character != null && character.grip > 0.01f ? character.grip : 8f;
        int upgrades = character != null ? GetUpgradeLevel(character.id, PartyCartStatType.Accuracy) : 0;
        return baseGrip + upgrades * GripPerUpgradeBox;
    }

    /// <summary>
    /// Returns how much faster the player's current build is relative to the starter baseline (30 m/s),
    /// used by AIController for 60% partial adaptive scaling.
    /// </summary>
    public static float GetPlayerSpeedAdvantageRatio(PartyCartCharacterOption character)
    {
        float effectiveSpeed = GetEffectiveSpeed(character);
        return Mathf.Max(0f, (effectiveSpeed - 30f) / 30f);
    }

    public static PartyCartRaceReward GrantRaceReward(int placement, bool didNotFinish, int driftCount, int bombHits, int shieldBlocks, int recoveryResets)
    {
        Initialize();

        int placementCoins;
        if (didNotFinish) placementCoins = 15;
        else if (placement == 1) placementCoins = 150;
        else if (placement == 2) placementCoins = 100;
        else if (placement == 3) placementCoins = 65;
        else placementCoins = 40;

        int driftCoins = Mathf.Min(50, Mathf.Max(0, driftCount) * 5);
        int combatCoins = Mathf.Max(0, bombHits) * 15 + Mathf.Max(0, shieldBlocks) * 10;
        int cleanCoins = (!didNotFinish && recoveryResets <= 0) ? 25 : 0;

        int subtotal = placementCoins + driftCoins + combatCoins + cleanCoins;
        float mult = GetDifficultyCoinMultiplier(Difficulty);
        int total = Mathf.Max(10, Mathf.RoundToInt(subtotal * mult));

        data.coins += total;
        Save();

        var parts = new List<string>();
        parts.Add(didNotFinish ? "DNF +" + placementCoins : "P" + placement + " +" + placementCoins);
        if (driftCoins > 0) parts.Add("DRIFT +" + driftCoins);
        if (combatCoins > 0) parts.Add("ITEMS +" + combatCoins);
        if (cleanCoins > 0) parts.Add("CLEAN +" + cleanCoins);
        if (mult > 1.01f) parts.Add(GetDifficultyName(Difficulty) + " " + mult.ToString("0.##") + "x");

        return new PartyCartRaceReward
        {
            PlacementCoins = placementCoins,
            DriftCoins = driftCoins,
            CombatCoins = combatCoins,
            CleanCoins = cleanCoins,
            DifficultyMultiplier = mult,
            TotalCoins = total,
            NewBalance = data.coins,
            BreakdownText = string.Join("  •  ", parts)
        };
    }

    public static bool IsCosmeticUnlocked(string characterId, PartyCartCosmeticOption cosmetic)
    {
        if (cosmetic == null) return false;
        if (cosmetic.IsDefault) return true;
        Initialize();
        string key = PartyCartCosmetics.GetStorageKey(characterId, cosmetic.Id);
        return ContainsId(data.unlockedCosmetics, key);
    }

    public static string GetEquippedCosmeticId(string characterId)
    {
        Initialize();
        if (string.IsNullOrWhiteSpace(characterId)) return PartyCartCosmetics.DefaultId;
        var entry = FindEquippedCosmetic(characterId, false);
        string id = entry != null && !string.IsNullOrWhiteSpace(entry.cosmeticId)
            ? entry.cosmeticId
            : PartyCartCosmetics.DefaultId;
        var opt = PartyCartCosmetics.GetOption(characterId, id);
        return IsCosmeticUnlocked(characterId, opt) ? opt.Id : PartyCartCosmetics.DefaultId;
    }

    public static int CountOwnedPaidCosmetics(string characterId)
    {
        var opts = PartyCartCosmetics.GetOptions(characterId);
        int count = 0;
        for (int i = 0; i < opts.Length; i++)
        {
            if (!opts[i].IsDefault && IsCosmeticUnlocked(characterId, opts[i]))
                count++;
        }
        return count;
    }

    public static bool TryPurchaseOrEquipCosmetic(PartyCartCharacterOption character, PartyCartCosmeticOption cosmetic, out string message, out bool purchased)
    {
        Initialize();
        purchased = false;
        if (character == null || cosmetic == null)
        {
            message = "Select a cosmetic first.";
            return false;
        }
        if (!IsUnlocked(character.id))
        {
            message = "UNLOCK " + character.displayName.ToUpperInvariant() + " BEFORE BUYING COSMETICS.";
            return false;
        }

        if (IsCosmeticUnlocked(character.id, cosmetic))
        {
            var eq = FindEquippedCosmetic(character.id, true);
            eq.cosmeticId = cosmetic.Id;
            Save();
            message = "EQUIPPED " + cosmetic.DisplayName + "!";
            return true;
        }

        int price = Mathf.Max(0, cosmetic.Price);
        if (data.coins < price)
        {
            int shortBy = price - data.coins;
            message = "NEED " + shortBy + " MORE COINS FOR " + cosmetic.DisplayName + ".";
            return false;
        }

        data.coins -= price;
        string key = PartyCartCosmetics.GetStorageKey(character.id, cosmetic.Id);
        if (!ContainsId(data.unlockedCosmetics, key))
            data.unlockedCosmetics.Add(key);
        var equipped = FindEquippedCosmetic(character.id, true);
        equipped.cosmeticId = cosmetic.Id;
        purchased = true;
        Save();
        message = "UNLOCKED & EQUIPPED " + cosmetic.DisplayName + "!";
        return true;
    }

    public static bool IsTopperUnlocked(PartyCartTopperOption topper)
    {
        if (topper == null) return false;
        if (topper.IsDefault) return true;
        Initialize();
        return ContainsId(data.unlockedToppers, topper.Id);
    }

    public static string GetEquippedTopperId(string characterId)
    {
        Initialize();
        var entry = FindEquippedCosmetic(characterId, false);
        var opt = PartyCartCosmetics.GetTopper(entry?.topperId);
        return IsTopperUnlocked(opt) ? opt.Id : PartyCartCosmetics.NoneId;
    }

    public static bool TryPurchaseOrEquipTopper(PartyCartCharacterOption character, PartyCartTopperOption topper, out string message, out bool purchased)
    {
        Initialize();
        purchased = false;
        if (character == null || topper == null) { message = "Select a topper first."; return false; }
        if (!IsUnlocked(character.id)) { message = "UNLOCK " + character.displayName.ToUpperInvariant() + " FIRST."; return false; }
        if (IsTopperUnlocked(topper))
        {
            var eq = FindEquippedCosmetic(character.id, true);
            eq.topperId = topper.Id;
            Save();
            message = topper.IsDefault ? "REMOVED TOPPER." : "EQUIPPED TOPPER: " + topper.DisplayName + "!";
            return true;
        }
        if (data.coins < topper.Price)
        {
            message = "NEED " + (topper.Price - data.coins) + " MORE COINS FOR " + topper.DisplayName + ".";
            return false;
        }
        data.coins -= topper.Price;
        if (!ContainsId(data.unlockedToppers, topper.Id)) data.unlockedToppers.Add(topper.Id);
        var equipped = FindEquippedCosmetic(character.id, true);
        equipped.topperId = topper.Id;
        purchased = true;
        Save();
        message = "UNLOCKED & EQUIPPED TOPPER: " + topper.DisplayName + "!";
        return true;
    }

    public static bool IsUnderglowUnlocked(PartyCartUnderglowOption underglow)
    {
        if (underglow == null) return false;
        if (underglow.IsDefault) return true;
        Initialize();
        return ContainsId(data.unlockedUnderglows, underglow.Id);
    }

    public static string GetEquippedUnderglowId(string characterId)
    {
        Initialize();
        var entry = FindEquippedCosmetic(characterId, false);
        var opt = PartyCartCosmetics.GetUnderglow(entry?.underglowId);
        return IsUnderglowUnlocked(opt) ? opt.Id : PartyCartCosmetics.OffId;
    }

    public static bool TryPurchaseOrEquipUnderglow(PartyCartCharacterOption character, PartyCartUnderglowOption underglow, out string message, out bool purchased)
    {
        Initialize();
        purchased = false;
        if (character == null || underglow == null) { message = "Select an underglow first."; return false; }
        if (!IsUnlocked(character.id)) { message = "UNLOCK " + character.displayName.ToUpperInvariant() + " FIRST."; return false; }
        if (IsUnderglowUnlocked(underglow))
        {
            var eq = FindEquippedCosmetic(character.id, true);
            eq.underglowId = underglow.Id;
            Save();
            message = underglow.IsDefault ? "UNDERGLOW TURNED OFF." : "EQUIPPED UNDERGLOW: " + underglow.DisplayName + "!";
            return true;
        }
        if (data.coins < underglow.Price)
        {
            message = "NEED " + (underglow.Price - data.coins) + " MORE COINS FOR " + underglow.DisplayName + ".";
            return false;
        }
        data.coins -= underglow.Price;
        if (!ContainsId(data.unlockedUnderglows, underglow.Id)) data.unlockedUnderglows.Add(underglow.Id);
        var equipped = FindEquippedCosmetic(character.id, true);
        equipped.underglowId = underglow.Id;
        purchased = true;
        Save();
        message = "UNLOCKED & EQUIPPED UNDERGLOW: " + underglow.DisplayName + "!";
        return true;
    }

    public static bool IsTrailUnlocked(PartyCartTrailOption trail)
    {
        if (trail == null) return false;
        if (trail.IsDefault) return true;
        Initialize();
        return ContainsId(data.unlockedTrails, trail.Id);
    }

    public static string GetEquippedTrailId(string characterId)
    {
        Initialize();
        var entry = FindEquippedCosmetic(characterId, false);
        var opt = PartyCartCosmetics.GetTrail(entry?.trailId);
        return IsTrailUnlocked(opt) ? opt.Id : PartyCartCosmetics.ClassicTrailId;
    }

    public static bool TryPurchaseOrEquipTrail(PartyCartCharacterOption character, PartyCartTrailOption trail, out string message, out bool purchased)
    {
        Initialize();
        purchased = false;
        if (character == null || trail == null) { message = "Select a trail first."; return false; }
        if (!IsUnlocked(character.id)) { message = "UNLOCK " + character.displayName.ToUpperInvariant() + " FIRST."; return false; }
        if (IsTrailUnlocked(trail))
        {
            var eq = FindEquippedCosmetic(character.id, true);
            eq.trailId = trail.Id;
            Save();
            message = "EQUIPPED TRAIL: " + trail.DisplayName + "!";
            return true;
        }
        if (data.coins < trail.Price)
        {
            message = "NEED " + (trail.Price - data.coins) + " MORE COINS FOR " + trail.DisplayName + ".";
            return false;
        }
        data.coins -= trail.Price;
        if (!ContainsId(data.unlockedTrails, trail.Id)) data.unlockedTrails.Add(trail.Id);
        var equipped = FindEquippedCosmetic(character.id, true);
        equipped.trailId = trail.Id;
        purchased = true;
        Save();
        message = "UNLOCKED & EQUIPPED TRAIL: " + trail.DisplayName + "!";
        return true;
    }

    private static EquippedCosmeticData FindEquippedCosmetic(string characterId, bool create)
    {
        for (int i = 0; i < data.equippedCosmetics.Count; i++)
        {
            var item = data.equippedCosmetics[i];
            if (item != null && string.Equals(item.id, characterId, StringComparison.OrdinalIgnoreCase))
                return item;
        }
        if (!create) return null;
        var created = new EquippedCosmeticData
        {
            id = characterId,
            cosmeticId = PartyCartCosmetics.DefaultId,
            topperId = PartyCartCosmetics.NoneId,
            underglowId = PartyCartCosmetics.OffId,
            trailId = PartyCartCosmetics.ClassicTrailId
        };
        data.equippedCosmetics.Add(created);
        return created;
    }

    private static VehicleUpgradeData FindUpgradeData(string characterId, bool create)
    {
        for (int i = 0; i < data.upgrades.Count; i++)
        {
            var item = data.upgrades[i];
            if (item != null && string.Equals(item.id, characterId, StringComparison.OrdinalIgnoreCase))
                return item;
        }
        if (!create) return null;
        var created = new VehicleUpgradeData { id = characterId };
        data.upgrades.Add(created);
        return created;
    }

    private static bool ContainsId(List<string> list, string id)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], id, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
