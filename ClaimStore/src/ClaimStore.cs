using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace ClaimStore.src
{
    public class ClaimStoreConfig
    {
        public int BlocksPerUnit { get; set; } = 5000;
        public int PricePerUnit { get; set; } = 3;
        public int PriceByArea { get; set; } = 50; 
    }

    public class ClaimStore : ModSystem
    {
        private int BlocksPerUnit = 5000;
        private int PricePerUnit = 3;
        private int PriceByArea = 20;
        private const string RequiredPrivilege = "areamodify";
        private ICoreServerAPI serverApi;
        private IServerNetworkChannel channel;
        private readonly HashSet<string> playersWithWindow = new HashSet<string>();

        public override void StartServerSide(ICoreServerAPI api)
        {
            base.StartServerSide(api);
            serverApi = api;

            // Lê ou cria config
            var config = api.LoadModConfig<ClaimStoreConfig>("config.json") ?? new ClaimStoreConfig();
            BlocksPerUnit = config.BlocksPerUnit;
            PricePerUnit = config.PricePerUnit;
            PriceByArea = config.PriceByArea;
            api.StoreModConfig(config, "config.json");

            channel = api.Network.RegisterChannel(StoreRules.ChannelName)
                .RegisterMessageType<StoreStateRequest>()
                .RegisterMessageType<StoreBuyRequest>()
                .RegisterMessageType<StoreState>()
                .RegisterMessageType<StoreOpenWindow>()
                .SetMessageHandler<StoreStateRequest>(OnStateRequest)
                .SetMessageHandler<StoreBuyRequest>(OnBuyRequest);
            api.Event.PlayerDisconnect += player => playersWithWindow.Remove(player.PlayerUID);

            api.ChatCommands
                .Create("claimstore")
                .WithDescription(Lang.Get("claimstore:command-description"))
                .RequiresPlayer()
                .RequiresPrivilege(RequiredPrivilege)
                .HandleWith(OnOpenCommand)

                // ====== SUBCOMANDO OPEN ======
                .BeginSubCommand("open")
                    .WithDescription(Lang.Get("claimstore:hotkey"))
                    .HandleWith(OnOpenCommand)
                .EndSubCommand()

                // ====== SUBCOMANDO CLAIM ======
                .BeginSubCommand("claim")
                    .BeginSubCommand("buy")
                        .WithDescription("Compra blocos de claim com engrenagens.")
                        .WithArgs(api.ChatCommands.Parsers.Int("quantidade"))
                        .HandleWith(OnBuyClaimCommand)
                    .EndSubCommand()
                    .BeginSubCommand("set")
                        .WithDescription("Configura preço/blocos por unidade (admin).")
                        .RequiresPrivilege("controlserver")
                        .WithArgs(api.ChatCommands.Parsers.Int("blocksPerUnit"), api.ChatCommands.Parsers.Int("pricePerUnit"))
                        .HandleWith(OnConfigClaimCommand)
                    .EndSubCommand()
                    .BeginSubCommand("stats")
                        .WithDescription("Mostra as configurações de claim.")
                        .HandleWith(OnStatsClaimCommand)
                    .EndSubCommand()
                .EndSubCommand()

                // ====== SUBCOMANDO AREA ======
                .BeginSubCommand("area")
                    .BeginSubCommand("buy")
                        .WithDescription("Compra áreas de claim adicionais.")
                        .WithArgs(api.ChatCommands.Parsers.Int("quantidade"))
                        .HandleWith(OnBuyAreaCommand)
                    .EndSubCommand()
                    .BeginSubCommand("set")
                        .WithDescription("Configura preço por área (admin).")
                        .RequiresPrivilege("controlserver")
                        .WithArgs(api.ChatCommands.Parsers.Int("priceByArea"))
                        .HandleWith(OnConfigAreaCommand)
                    .EndSubCommand()
                    .BeginSubCommand("stats")
                        .WithDescription("Mostra o preço por área.")
                        .HandleWith(OnStatsAreaCommand)
                    .EndSubCommand()
                .EndSubCommand();
        }

        // ==== JANELA ====
        private TextCommandResult OnOpenCommand(TextCommandCallingArgs args)
        {
            IServerPlayer player = args.Caller.Player as IServerPlayer;
            if (!playersWithWindow.Contains(player.PlayerUID))
                return TextCommandResult.Error(Text(player, "error-no-window"));

            channel.SendPacket(new StoreOpenWindow(), player);
            return TextCommandResult.Success();
        }

        // ==== CLAIM ====
        private TextCommandResult OnStatsClaimCommand(TextCommandCallingArgs args)
        {
            return TextCommandResult.Success(
                $"Blocos por unidade: {BlocksPerUnit}, Preço por unidade: {PricePerUnit} engrenagens."
            );
        }

        private TextCommandResult OnConfigClaimCommand(TextCommandCallingArgs args)
        {
            BlocksPerUnit = (int)args[0];
            PricePerUnit = (int)args[1];
            serverApi.StoreModConfig(new ClaimStoreConfig { BlocksPerUnit = BlocksPerUnit, PricePerUnit = PricePerUnit, PriceByArea = PriceByArea }, "config.json");
            return TextCommandResult.Success($"Configuração de claim atualizada: {BlocksPerUnit} blocos por {PricePerUnit} engrenagens.");
        }

        private TextCommandResult OnBuyClaimCommand(TextCommandCallingArgs args)
        {
            return BuyFromCommand(args, StoreItem.ClaimBlocks);
        }

        // ==== AREA ====
        private TextCommandResult OnStatsAreaCommand(TextCommandCallingArgs args)
        {
            return TextCommandResult.Success($"Preço por área: {PriceByArea} engrenagens.");
        }

        private TextCommandResult OnConfigAreaCommand(TextCommandCallingArgs args)
        {
            PriceByArea = (int)args[0];
            serverApi.StoreModConfig(new ClaimStoreConfig { BlocksPerUnit = BlocksPerUnit, PricePerUnit = PricePerUnit, PriceByArea = PriceByArea }, "config.json");
            return TextCommandResult.Success($"Preço por área atualizado para {PriceByArea} engrenagens.");
        }

        private TextCommandResult OnBuyAreaCommand(TextCommandCallingArgs args)
        {
            return BuyFromCommand(args, StoreItem.ClaimAreas);
        }

        // ==== COMPRA (comandos e janela) ====
        private TextCommandResult BuyFromCommand(TextCommandCallingArgs args, StoreItem item)
        {
            IServerPlayer player = args.Caller.Player as IServerPlayer;
            bool success = TryBuy(player, item, (int)args[0], null, out string message);
            return success ? TextCommandResult.Success(message) : TextCommandResult.Error(message);
        }

        private bool TryBuy(IServerPlayer player, StoreItem item, int quantidade, long? expectedCost, out string message)
        {
            bool blocks = item == StoreItem.ClaimBlocks;
            int oldValue = blocks ? player.ServerData.ExtraLandClaimAllowance : player.ServerData.ExtraLandClaimAreas;

            if (quantidade <= 0)
            {
                message = Text(player, "error-not-positive");
                return false;
            }
            if ((long)oldValue + quantidade > int.MaxValue)
            {
                message = Text(player, "error-too-large");
                return false;
            }

            long cost = blocks
                ? StoreRules.BlocksCost(quantidade, BlocksPerUnit, PricePerUnit)
                : StoreRules.AreasCost(quantidade, PriceByArea);

            if (expectedCost != null && expectedCost != cost)
            {
                message = Text(player, "error-price-changed");
                return false;
            }
            if (!TrySpendGears(player, cost))
            {
                message = Text(player, "error-not-enough", cost);
                return false;
            }

            int newValue = oldValue + quantidade;
            if (blocks) player.ServerData.ExtraLandClaimAllowance = newValue;
            else player.ServerData.ExtraLandClaimAreas = newValue;

            PlayPurchaseSound(player);
            message = Text(player, blocks ? "bought-blocks" : "bought-areas", quantidade, cost);
            return true;
        }

        private static string Text(IServerPlayer player, string key, params object[] args)
        {
            // GetL lança exceção se o idioma não estiver carregado no servidor
            string language = player.LanguageCode;
            if (language == null || !Lang.AvailableLanguages.ContainsKey(language)) language = Lang.DefaultLocale;
            return Lang.GetL(language, "claimstore:" + key, args);
        }

        // ==== REDE ====
        private void OnStateRequest(IServerPlayer player, StoreStateRequest request)
        {
            playersWithWindow.Add(player.PlayerUID);
            SendState(player, null, true);
        }

        private void OnBuyRequest(IServerPlayer player, StoreBuyRequest request)
        {
            string message;
            bool success = false;
            if (!player.HasPrivilege(RequiredPrivilege)) message = Text(player, "error-no-privilege");
            else if (!Enum.IsDefined(request.Item)) return;
            else success = TryBuy(player, request.Item, request.Quantity, request.ExpectedCost, out message);

            SendState(player, message, success);
        }

        private void SendState(IServerPlayer player, string message, bool success)
        {
            channel.SendPacket(new StoreState
            {
                BlocksPerUnit = BlocksPerUnit,
                PricePerUnit = PricePerUnit,
                PriceByArea = PriceByArea,
                TotalBlocks = (long)player.Role.LandClaimAllowance + player.ServerData.ExtraLandClaimAllowance,
                TotalAreas = (long)player.Role.LandClaimMaxAreas + player.ServerData.ExtraLandClaimAreas,
                Message = message,
                Success = success
            }, player);
        }

        // ==== AUXILIARES ====
        private bool TrySpendGears(IServerPlayer player, long amount)
        {
            if (StoreRules.CountGears(player) < amount) return false;
            return RemoveGears(player, (int)amount);
        }

        private bool RemoveGears(IServerPlayer player, int amount)
        {
            int remaining = amount;
            foreach (var inv in StoreRules.GearInventories(player))
            {
                for (int i = 0; i < inv.Count && remaining > 0; i++)
                {
                    var slot = inv[i];
                    if (StoreRules.IsGear(slot))
                    {
                        int toRemove = Math.Min(slot.Itemstack.StackSize, remaining);
                        slot.Itemstack.StackSize -= toRemove;
                        remaining -= toRemove;
                        if (slot.Itemstack.StackSize <= 0) slot.Itemstack = null;
                        inv.MarkSlotDirty(i);
                    }
                }
            }
            return remaining <= 0;
        }

        private void PlayPurchaseSound(IServerPlayer player)
        {
            player.Entity.World.PlaySoundAt(new AssetLocation("sounds/effect/cashregister"), player.Entity, null, false, 16f);
        }
    }
}
