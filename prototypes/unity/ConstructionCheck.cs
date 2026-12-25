using System;
using UnityEngine;
using static Skifia.Prototypes.InventoryState;

namespace Skifia.Prototypes
{
    // The hosted Mac launches the packaged player twice with one throwaway
    // save. Exercise the same edits and colliders as free play, without input.
    internal static class ConstructionCheck
    {
        static void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Construction check failed at " + step);
        }

        internal static void Run(InventorySession session, bool restart)
        {
            var tool = session.Build;
            var site = tool.Site;
            Check(site.Loaded, "spawn streaming");
            var deck = new Ray(BuildSite.Origin(0, 0) + Vector3.up * 1.5f, Vector3.down);
            var door = new Ray(BuildSite.Origin(-1, 0) + new Vector3(0, 1.3f, 2.1f), Vector3.back);
            var chest = new Ray(BuildSite.Origin(-1, 0) + Vector3.up * 1.65f, Vector3.down);
            void Place(Part kind, int x, int z, int turn = 0)
            {
                var piece = new Piece(kind, x, z, turn);
                site.Preview(piece, true);
                var error = tool.Place(piece);
                Check(error == BuildError.None, $"place {kind} ({error})");
            }
            if (!restart)
            {
                Check(site.Count == 0, "empty plot");
                for (int x = -2; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    Check(site.Seated(x, z), $"pile depth {x},{z}");
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * 36f * Mathf.Deg2Rad;
                    Check(BuildSession.Sector(new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 100f, 1f) == i,
                        "picker direction " + i);
                }
                site.ShowGrid();
                Place(Part.Foundation, 1, -1);
                Place(Part.Foundation, 1, 0);
                Place(Part.Wall, 1, 0, 1);
                Place(Part.Wall, 1, 0);
                Place(Part.Floor, 1, 0);
                Place(Part.Stairs, 1, -1);
                var steps = new Ray(BuildSite.Origin(1, -1) + Vector3.up * 3f, Vector3.down);
                Check(site.Pick(steps, out _) == 5, "stair ramp");
                for (int i = 5; i >= 0; i--) Check(tool.Change(i, true) == BuildError.None, "refund");
                Check(site.Count == 0 && session.Items.Stock(Grade.Twig) == 18, "clean plot");

                Place(Part.Foundation, -1, 0);
                var invalid = new Piece(Part.Balcony, 0, 0);
                site.Preview(invalid, false);
                Physics.SyncTransforms();
                var before = session.Items;
                Check(site.Pick(deck, out var ground) == -1 && ground.collider &&
                    site.Snap(Part.Balcony, 0, ground.point).X == 0 && ground.point.y < BuildSite.Deck,
                    "non-blocking preview and terrain snap");
                Check(tool.Place(invalid) == BuildError.Unsupported && session.Items == before &&
                    site.Count == 1 && before.Stock(Grade.Twig) == 17, "unsupported balcony");
                Place(Part.Pillar, 0, 0);
                Place(Part.Balcony, 0, 0);
                Place(Part.Rail, 0, 0, 1);
                Check(tool.Change(0, true) == BuildError.Dependent && site.Count == 4, "support removal");
                for (int i = 0; i < 4; i++) Check(tool.Change(3, false) == BuildError.None, "upgrade");
                Place(Part.Wall, -1, 0, 3);
                Place(Part.Door, -1, 0);
                Place(Part.Roof, -1, 0);
                Place(Part.Chest, -1, 0);
                Check(site.Pick(door, out _) == 5, "closed door");
                Check(tool.Door(5) == BuildError.None, "open door");
                session.OpenHome();
                session.Transfer(Main + 2);
                session.Close(false);
                Check(tool.Change(7, true) == BuildError.Loaded, "loaded chest");
                site.Stream(true, 81f, session.Items.Plan);
                Check(site.Count == 0 && site.Pick(deck, out _) == -1, "unload");
                site.Stream(true, 65f, session.Items.Plan);
            }
            var items = session.Items;
            var plan = items.Plan;
            Check(site.Count == 8 && plan.Pieces.Count == 8 && plan.Stability(2) == 94 &&
                plan.Pieces[3].Tier == Grade.HQM && plan.Pieces[5].Open, "restored structure");
            Check(site.Pick(door, out _) != 5 && site.Pick(deck, out _) == 2 &&
                site.Pick(chest, out _) == 7, "restored collision");
            Check(items.Stock(Grade.Wood) == 8 && items.Stock(Grade.Stone) == 10 &&
                items.Stock(Grade.Sheet) == 11 && items.Stock(Grade.HQM) == 5, "materials");
            Check(items.Count(Chest) == 0 && items.Count(Bag) == 5, "beach chest and backpack");
            session.OpenHome();
            Check(items.Item(Chest) == ItemId.Cloth && items.Count(Chest) == 6, "home chest");
            session.Close(false);
            Check(!items.HomeActive && items.Count(Chest) == 0, "independent storage");
            Debug.Log(restart ? "UNITY_BUILD_RESTART_OK pieces=8 door=open cloth=6" :
                "UNITY_BUILD_OK parts=10 balcony=94 rail=HQM stream=1");
        }
    }
}
