using System;
using System.Collections.Generic;
using Cricket.Core;
using UnityEngine;

namespace Cricket
{
    public enum Slot { Skin, Outfit, Bat, Decal, Helmet, Ball, Pitch, Stadium }

    public class Item
    {
        public Slot Slot; public string Name; public int Price; public Color A, B;
        public string Id => Slot + ":" + Name;
    }

    public static class Catalog
    {
        public static readonly List<Item> All = new List<Item>();
        static void Add(Slot s, string name, int price, string a, string b = "#FFFFFF")
        {
            ColorUtility.TryParseHtmlString(a, out var ca); ColorUtility.TryParseHtmlString(b, out var cb);
            All.Add(new Item { Slot = s, Name = name, Price = price, A = ca, B = cb });
        }

        static Catalog()
        {
            // Skin tones are always free.
            Add(Slot.Skin, "Porcelain", 0, "#F3D3BD"); Add(Slot.Skin, "Sand", 0, "#E2B08C"); Add(Slot.Skin, "Honey", 0, "#C98E63");
            Add(Slot.Skin, "Almond", 0, "#A86E48"); Add(Slot.Skin, "Chestnut", 0, "#7E4C2F"); Add(Slot.Skin, "Espresso", 0, "#4E2D1E");
            // A = accent/shirt, B = trousers. "Team kit" uses the selected nation's colours.
            Add(Slot.Outfit, "Team kit", 0, "#FFFFFF"); Add(Slot.Outfit, "Classic whites", 0, "#F4F1E6", "#F4F1E6");
            Add(Slot.Outfit, "Midnight", 800, "#141A33", "#20294F"); Add(Slot.Outfit, "Neon", 1500, "#39FF88", "#101418");
            Add(Slot.Outfit, "Royal gold", 4000, "#D9A520", "#3A2A06");
            Add(Slot.Bat, "Willow", 0, "#E3C08D"); Add(Slot.Bat, "Ebony", 600, "#2B221D");
            Add(Slot.Bat, "Crimson", 1200, "#B3202C"); Add(Slot.Bat, "Ice", 2200, "#BFE9FF"); Add(Slot.Bat, "Gold", 5000, "#F2C230");
            Add(Slot.Decal, "None", 0, "#00000000"); Add(Slot.Decal, "Stripe", 300, "#D7263D");
            Add(Slot.Decal, "Chevron", 700, "#1B6DFF"); Add(Slot.Decal, "Bolt", 1400, "#FFB000"); Add(Slot.Decal, "Star", 2500, "#7B2FF7");
            Add(Slot.Helmet, "Team", 0, "#FFFFFF"); Add(Slot.Helmet, "Carbon", 700, "#222428");
            Add(Slot.Helmet, "Flame", 1600, "#FF5A1F"); Add(Slot.Helmet, "Chrome", 3500, "#C9D2DC");
            Add(Slot.Ball, "Match red", 0, "#A3111B"); Add(Slot.Ball, "Night white", 500, "#F5F5F0");
            Add(Slot.Ball, "Day-night pink", 900, "#FF5FA2"); Add(Slot.Ball, "Solar", 2000, "#D7FF2F");
            Add(Slot.Pitch, "Hard deck", 0, "#CDBA8C"); Add(Slot.Pitch, "Green top", 900, "#8FA765");
            Add(Slot.Pitch, "Dust bowl", 900, "#B98C5A"); Add(Slot.Pitch, "Red soil", 1800, "#A8553A");
            // A = sky, B = seats
            Add(Slot.Stadium, "Summer oval", 0, "#8EC9F0", "#2B5DA8"); Add(Slot.Stadium, "Golden hour", 1500, "#F2A35E", "#8E2F3F");
            Add(Slot.Stadium, "Floodlit night", 2500, "#0A1026", "#C7372F"); Add(Slot.Stadium, "Neon arena", 6000, "#1B0833", "#00C2A8");
        }

        public static IEnumerable<Item> In(Slot s) => All.FindAll(i => i.Slot == s);
    }

    public class Team
    {
        public string Name; public Color Shirt, Trousers;
        static Team T(string n, string a, string b)
        {
            ColorUtility.TryParseHtmlString(a, out var ca); ColorUtility.TryParseHtmlString(b, out var cb);
            return new Team { Name = n, Shirt = ca, Trousers = cb };
        }
        public static readonly Team[] All = {
            T("England", "#C8102E", "#0B1F4B"), T("Australia", "#FFCD00", "#00563F"), T("India", "#1565D8", "#0E3E8A"),
            T("Pakistan", "#0B7A3B", "#064D25"), T("South Africa", "#0E8A4F", "#F2B705"), T("New Zealand", "#17181C", "#2C2E35"),
            T("West Indies", "#7A1F3D", "#4E1026"), T("Sri Lanka", "#1C3F94", "#F5B400"),
        };
    }

    [Serializable]
    public class SaveData
    {
        public int Coins = 500;
        public bool NoAds;
        public List<string> Owned = new List<string>();
        public List<string> Equipped = new List<string>();
        public Career Career = new Career();
    }

    public static class Profile
    {
        const string Key = "egfcg.save.v1";
        static SaveData data;
        public static SaveData Data => data ??= Load();

        static SaveData Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            return string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json);
        }

        public static void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); }

        public static bool Owns(Item i) => i.Price == 0 || Data.Owned.Contains(i.Id);

        public static Item Equipped(Slot s)
        {
            Item first = null;
            foreach (var i in Catalog.In(s))
            {
                first ??= i;
                if (Data.Equipped.Contains(i.Id) && Owns(i)) return i;
            }
            return first;
        }

        public static bool BuyOrEquip(Item i)
        {
            if (!Owns(i))
            {
                if (Data.Coins < i.Price) return false;
                Data.Coins -= i.Price; Data.Owned.Add(i.Id);
            }
            Data.Equipped.RemoveAll(id => id.StartsWith(i.Slot + ":"));
            Data.Equipped.Add(i.Id);
            Save();
            return true;
        }
    }
}
