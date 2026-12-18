using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Skifia.Prototypes
{
    // The seed 1701 trial has one clock, even when a site is unloaded.
    // Physics and patrol rendering belong to the scene.
    [Serializable]
    public sealed class Outing
    {
        const int Minute = 3600, Lifetime = 30 * Minute;
        public int tick, actions_done, player_scrap, scrap_capacity = 9, storage_scrap = 9;
        public bool storage_open, door_open, vehicle_occupied;
        public float car_east = 960, car_south = 1264;
        public int cargo, condition_pct = 100;
        public int energy = 360, blanks = 180, fittings, output_capacity = 90;

        // Interaction fixture. One support socket and one balcony slot.
        public int timber = 2, chest_scrap, worn, bag_scrap, bag_gear, bag_until, torch_until;
        public bool support, balcony, learned_recipe, torch_in_hand, bag_floating, torch_sunk;

        public void Advance()
        {
            tick++;
            if (tick % Minute == 0 && energy >= 4 && blanks >= 2 && fittings < output_capacity)
            {
                energy -= 4;
                blanks -= 2;
                fittings++;
            }
            if (tick == bag_until)
            {
                bag_until = bag_gear = bag_scrap = 0;
                bag_floating = false;
            }
            if (tick == torch_until)
            {
                torch_until = 0;
                torch_sunk = false;
            }
        }

        public int Transfer(int request)
        {
            if (!storage_open || request <= 0) return 0;
            int count = Math.Max(0, Math.Min(request, Math.Min(storage_scrap, scrap_capacity - player_scrap)));
            storage_scrap -= count;
            player_scrap += count;
            return count;
        }

        public bool Interact(string action, float east, float south)
        {
            if (action == "") return true;
            if (vehicle_occupied && action != "park_exit") return false;
            bool Near(float x, float z) => (east - x) * (east - x) + (south - z) * (south - z) <= 4;
            switch (action)
            {
                case "open_storage":
                case "take_scrap":
                case "close_storage":
                    if (!Near(985, 1104)) return false;
                    if (action == "take_scrap")
                    {
                        if (Transfer(1) != 1) return false;
                    }
                    else
                    {
                        if (storage_open == (action == "open_storage")) return false;
                        storage_open = !storage_open;
                    }
                    break;
                case "board":
                case "park_exit":
                    if (storage_open || vehicle_occupied == (action == "board")) return false;
                    if (!Near(car_east, car_south)) return false;
                    vehicle_occupied = !vehicle_occupied;
                    break;
                case "open_in":
                case "open_out":
                case "close_in":
                case "close_out":
                    if (!Near(861, 1236) || door_open == (action == "open_in" || action == "open_out"))
                        return false;
                    door_open = !door_open;
                    break;
                default:
                    return false;
            }
            actions_done++;
            return true;
        }

        public bool AddSupport()
        {
            if (support || timber < 1) return false;
            timber--;
            support = true;
            return true;
        }

        public bool BuildBalcony()
        {
            if (!support || balcony || timber < 1) return false;
            timber--;
            balcony = true;
            return true;
        }

        // One bag and one loose torch slot. Reject overwriting existing drops.
        public bool DropGear(bool water)
        {
            if (bag_until > 0 || (torch_in_hand && torch_until > 0)) return false;
            if (torch_in_hand)
            {
                torch_in_hand = false;
                torch_sunk = water;
                torch_until = tick + Lifetime;
            }
            if (worn + player_scrap > 0)
            {
                bag_gear = worn;
                bag_scrap = player_scrap;
                worn = player_scrap = 0;
                bag_floating = water;
                bag_until = tick + Lifetime;
            }
            return true;
        }

        public bool CollectBag()
        {
            if (bag_until == 0 || player_scrap + bag_scrap > scrap_capacity) return false;
            player_scrap += bag_scrap;
            worn += bag_gear;
            bag_scrap = bag_gear = bag_until = 0;
            bag_floating = false;
            return true;
        }

        public Outing Wipe(bool confirmed) =>
            confirmed ? new Outing { learned_recipe = this.learned_recipe } : this;

        // Only the disposable probe supplies a path. Check integrity before
        // attempting to parse a partial save or replacing the recovery copy.
        static string Digest(string data)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(data)));
        }

        static Outing Read(string path)
        {
            if (!File.Exists(path)) return null;
            string data = File.ReadAllText(path);
            int stop = data.IndexOf('\n');
            if (stop < 0 || data.Substring(0, stop) != Digest(data.Substring(stop + 1))) return null;
            return JsonUtility.FromJson<Outing>(data.Substring(stop + 1));
        }

        static Outing Recover(string path) => Read(path) ?? Read(path + ".bak");

        void Save(string path)
        {
            if (Read(path) != null) File.Copy(path, path + ".bak", true);
            string data = JsonUtility.ToJson(this);
            File.WriteAllText(path, Digest(data) + "\n" + data);
        }

        public static bool Verify()
        {
            string path = Path.Combine(Application.temporaryCachePath, $"outing-{Guid.NewGuid():N}.tmp");
            try
            {
                return Exercise(path);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        static bool Exercise(string path)
        {
            var s = new Outing { storage_scrap = 5, scrap_capacity = 2 };
            if (s.Interact("open_storage", 786, 1280) || !s.Interact("open_storage", 985, 1104) ||
                s.Transfer(5) != 2 || s.Transfer(1) != 0 || !s.Interact("close_storage", 985, 1104))
                return false;
            if (s.BuildBalcony() || s.timber != 2) return false;
            if (!s.AddSupport() || s.AddSupport()) return false;
            if (!s.BuildBalcony() || s.BuildBalcony() || s.timber != 0) return false;
            s.chest_scrap = 4;
            s.learned_recipe = true;
            s.condition_pct = 79;
            s.cargo = 7;
            if (!s.Interact("board", 960, 1264) || !s.Interact("park_exit", 960, 1264)) return false;
            s.worn = 1;
            s.torch_in_hand = true;
            if (!s.DropGear(true) || !s.torch_sunk || !s.bag_floating || s.torch_in_hand ||
                s.player_scrap != 0 || s.worn != 0 || s.bag_gear != 1 || s.bag_scrap != 2)
                return false;
            for (int i = 0; i < 12 * Minute; i++) s.Advance();
            if (!s.CollectBag() || s.CollectBag()) return false;
            s.Save(path);
            var r = Recover(path);
            if (r == null || r.tick != s.tick || r.Wipe(false) != r || !r.learned_recipe ||
                r.torch_until - r.tick != 18 * Minute || !r.torch_sunk || r.bag_until != 0 || r.worn != 1 ||
                r.storage_scrap != 3 || r.player_scrap != 2 || r.timber != 0 || !r.support || !r.balcony || r.chest_scrap != 4 ||
                r.cargo != 7 || r.condition_pct != 79 || r.vehicle_occupied || r.car_east != 960 || r.car_south != 1264)
                return false;
            for (int i = 0; i < 5 * Minute; i++) r.Advance();
            if (!r.DropGear(false) || r.torch_until - r.tick != 13 * Minute) return false;
            for (int i = 0; i < 13 * Minute; i++) r.Advance();
            if (r.torch_until != 0 || r.bag_until - r.tick != 17 * Minute || r.bag_floating) return false;
            r.Save(path);
            File.WriteAllText(path, "truncated");
            r = Recover(path);
            if (r == null || r.tick != s.tick || r.Wipe(true).tick != 0 || !r.Wipe(true).learned_recipe)
                return false;

            return Workshop(false) && Workshop(true);
        }

        static bool Workshop(bool unload)
        {
            var factory = new Outing { energy = 12, blanks = 10, output_capacity = 2 };
            for (int i = 0; i < 5 * Minute; i++)
            {
                if (unload && i == Minute)
                    factory = JsonUtility.FromJson<Outing>(JsonUtility.ToJson(factory));
                factory.Advance();
            }
            if (factory.energy != 4 || factory.blanks != 6 || factory.fittings != 2) return false;
            factory.fittings--;
            for (int i = 0; i < Minute; i++) factory.Advance();
            return factory.energy == 0 && factory.blanks == 4 && factory.fittings == 2;
        }
    }
}
