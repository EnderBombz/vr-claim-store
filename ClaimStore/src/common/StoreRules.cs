using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ClaimStore.src
{
    /// <summary>Regras usadas tanto pelo servidor quanto pela janela da loja.</summary>
    public static class StoreRules
    {
        public const string ChannelName = "claimstore";
        public static readonly AssetLocation GearCode = new AssetLocation("gear-rusty");

        public static long BlocksCost(int blocks, int blocksPerUnit, int pricePerUnit)
        {
            return (long)Math.Ceiling((blocks / (double)blocksPerUnit) * pricePerUnit);
        }

        public static long AreasCost(int areas, int priceByArea)
        {
            return (long)areas * priceByArea;
        }

        public static IEnumerable<IInventory> GearInventories(IPlayer player)
        {
            string[] names =
            {
                GlobalConstants.characterInvClassName,
                GlobalConstants.hotBarInvClassName,
                GlobalConstants.backpackInvClassName
            };
            foreach (string name in names)
            {
                IInventory inv = player.InventoryManager.GetOwnInventory(name);
                if (inv != null) yield return inv;
            }
        }

        public static bool IsGear(ItemSlot slot)
        {
            return slot?.Itemstack?.Collectible?.Code != null && slot.Itemstack.Collectible.Code.Equals(GearCode);
        }

        public static int CountGears(IPlayer player)
        {
            int total = 0;
            foreach (IInventory inv in GearInventories(player))
            {
                for (int i = 0; i < inv.Count; i++)
                {
                    if (IsGear(inv[i])) total += inv[i].Itemstack.StackSize;
                }
            }
            return total;
        }
    }
}
