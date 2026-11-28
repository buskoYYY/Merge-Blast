using UnityEngine;

namespace MergeBlast
{
    public enum Upgrade { FireRate, Damage, Income }

    /// <summary>Meta progression: coins, wave number and three cannon upgrades.</summary>
    public static class Meta
    {
        public const int MaxLevel = 10;

        public static int Coins
        {
            get => PlayerPrefs.GetInt("coins", 0);
            set { PlayerPrefs.SetInt("coins", value); PlayerPrefs.Save(); }
        }

        /// <summary>0-based wave index; grows on every victory.</summary>
        public static int Wave
        {
            get => PlayerPrefs.GetInt("wave", 0);
            set { PlayerPrefs.SetInt("wave", value); PlayerPrefs.Save(); }
        }

        public static int Level(Upgrade u) => PlayerPrefs.GetInt("up_" + (int)u, 0);
        static void SetLevel(Upgrade u, int lvl) { PlayerPrefs.SetInt("up_" + (int)u, lvl); PlayerPrefs.Save(); }

        public static bool IsMaxed(Upgrade u) => Level(u) >= MaxLevel;

        public static int Cost(Upgrade u)
        {
            // First upgrade is reachable after ~1 lost fight (~20–25 coins).
            float baseCost = u switch { Upgrade.FireRate => 20f, Upgrade.Damage => 25f, _ => 20f };
            return Mathf.RoundToInt(baseCost * Mathf.Pow(1.45f, Level(u)) / 5f) * 5;
        }

        public static float FireRate(int lvl) => 11f + 1.5f * lvl;
        public static float Damage(int lvl) => 1.35f + 0.35f * lvl;
        public static float Income(int lvl) => 1f + 0.25f * lvl;

        public static float FireRate() => FireRate(Level(Upgrade.FireRate));
        public static float Damage() => Damage(Level(Upgrade.Damage));
        public static float Income() => Income(Level(Upgrade.Income));

        public static string Title(Upgrade u) => u switch
        {
            Upgrade.FireRate => "СКОРОСТРЕЛЬНОСТЬ",
            Upgrade.Damage => "УРОН",
            _ => "ДОХОД",
        };

        public static string Stat(Upgrade u, int lvl) => u switch
        {
            Upgrade.FireRate => $"{FireRate(lvl):0.#} выстр/с",
            Upgrade.Damage => $"{Damage(lvl):0.0#} за пулю",
            _ => $"×{Income(lvl):0.00} монет",
        };

        public static string StatLine(Upgrade u)
        {
            int l = Level(u);
            return IsMaxed(u) ? Stat(u, l) : $"{Stat(u, l)}  →  <color=#3DDC84>{Stat(u, l + 1)}</color>";
        }

        public static bool CanBuy(Upgrade u) => !IsMaxed(u) && Coins >= Cost(u);

        public static bool AnyAffordable => CanBuy(Upgrade.FireRate) || CanBuy(Upgrade.Damage) || CanBuy(Upgrade.Income);

        public static bool TryBuy(Upgrade u)
        {
            if (!CanBuy(u)) return false;
            Coins -= Cost(u);
            SetLevel(u, Level(u) + 1);
            return true;
        }
    }
}
