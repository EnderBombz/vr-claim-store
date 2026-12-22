using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ClaimStore.src
{
    /// <summary>Janela da loja: saldo no topo e um cartão para cada item à venda.</summary>
    public class GuiDialogClaimStore : GuiDialog
    {
        private const double Width = 460;
        private const double CardHeight = 150;
        private const int MaxUnits = 100000;

        private readonly IClientNetworkChannel channel;
        private readonly string hotkeyCode;
        private readonly int[] units = { 1, 1 };

        private StoreState state;
        private int gears;
        private bool waiting;
        private bool updatingInput;
        private long tickId;

        public override string ToggleKeyCombinationCode => hotkeyCode;

        public GuiDialogClaimStore(ICoreClientAPI capi, IClientNetworkChannel channel, string hotkeyCode) : base(capi)
        {
            this.channel = channel;
            this.hotkeyCode = hotkeyCode;
        }

        public override void OnGuiOpened()
        {
            base.OnGuiOpened();
            state = null;
            waiting = false;
            units[0] = units[1] = 1;
            gears = StoreRules.CountGears(capi.World.Player);
            ComposeDialog();
            Refresh();
            channel.SendPacket(new StoreStateRequest());
            // Mantém o saldo certo se o jogador mexer no inventário com a janela aberta
            tickId = capi.Event.RegisterGameTickListener(_ => UpdateGears(), 250);
        }

        public override void OnGuiClosed()
        {
            base.OnGuiClosed();
            capi.Event.UnregisterGameTickListener(tickId);
        }

        public void OnState(StoreState newState)
        {
            state = newState;
            waiting = false;
            if (!IsOpened()) return;

            gears = StoreRules.CountGears(capi.World.Player);
            Refresh();
            if (!string.IsNullOrEmpty(newState.Message)) SetStatus(newState.Message, newState.Success);
        }

        private void ComposeDialog()
        {
            double top = GuiStyle.TitleBarHeight;
            double cardsY = top + 50;
            double statusY = cardsY + 2 * (CardHeight + 12);

            ElementBounds content = ElementBounds.Fixed(0, 0, Width, statusY + 44);
            ElementBounds background = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            background.BothSizing = ElementSizing.FitToChildren;
            background.WithChildren(content);
            ElementBounds dialog = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);

            GuiComposer composer = capi.Gui.CreateCompo("claimstore", dialog)
                .AddShadedDialogBG(background)
                .AddDialogTitleBar(Lang.Get("claimstore:title"), () => TryClose())
                .BeginChildElements(background);

            Item gear = capi.World.GetItem(StoreRules.GearCode);
            if (gear != null)
            {
                var icon = new ItemstackTextComponent(capi, new ItemStack(gear), 36);
                composer.AddRichtext(new RichTextComponentBase[] { icon }, ElementBounds.Fixed(0, top, 40, 40));
            }
            composer.AddDynamicText("", CairoFont.WhiteSmallishText(), ElementBounds.Fixed(48, top + 8, Width - 48, 28), "gears");

            AddCard(composer, StoreItem.ClaimBlocks, "claimstore:blocks-title", cardsY);
            AddCard(composer, StoreItem.ClaimAreas, "claimstore:areas-title", cardsY + CardHeight + 12);

            SingleComposer = composer
                .AddDynamicText("", CairoFont.WhiteSmallText().WithColor(GuiStyle.SuccessTextColor), ElementBounds.Fixed(0, statusY, Width, 44), "status-ok")
                .AddDynamicText("", CairoFont.WhiteSmallText().WithColor(GuiStyle.ErrorTextColor), ElementBounds.Fixed(0, statusY, Width, 44), "status-error")
                .EndChildElements()
                .Compose();

            for (int i = 0; i < units.Length; i++)
            {
                SingleComposer.GetNumberInput("qty" + i).IntMode = true;
                SetInput(i, units[i]);
            }
        }

        private void AddCard(GuiComposer composer, StoreItem item, string titleKey, double y)
        {
            int i = (int)item;
            const double pad = 12;
            double rowY = y + 66;

            composer
                .AddInset(ElementBounds.Fixed(0, y, Width, CardHeight), 2, 0.85f)
                .AddStaticText(Lang.Get(titleKey), CairoFont.WhiteSmallishText(), ElementBounds.Fixed(pad, y + 10, 200, 26))
                .AddDynamicText("", CairoFont.WhiteDetailText().WithOrientation(EnumTextOrientation.Right), ElementBounds.Fixed(210, y + 14, Width - 210 - pad, 22), "limit" + i)
                .AddDynamicText("", CairoFont.WhiteDetailText(), ElementBounds.Fixed(pad, y + 38, Width - 2 * pad, 22), "price" + i)
                .AddSmallButton("-", () => ChangeUnits(i, -1), ElementBounds.Fixed(pad, rowY, 34, 30), EnumButtonStyle.Normal, "minus" + i)
                .AddNumberInput(ElementBounds.Fixed(pad + 42, rowY, 90, 30), text => OnTyped(i, text), CairoFont.WhiteSmallText(), "qty" + i)
                .AddSmallButton("+", () => ChangeUnits(i, 1), ElementBounds.Fixed(pad + 140, rowY, 34, 30), EnumButtonStyle.Normal, "plus" + i)
                .AddSmallButton(Lang.Get("claimstore:max"), () => SetMax(i), ElementBounds.Fixed(pad + 182, rowY, 80, 30), EnumButtonStyle.Normal, "max" + i)
                .AddSmallButton(Lang.Get("claimstore:buy"), () => Buy(item), ElementBounds.Fixed(Width - pad - 130, rowY, 130, 30), EnumButtonStyle.Normal, "buy" + i)
                .AddDynamicText("", CairoFont.WhiteSmallText(), ElementBounds.Fixed(pad, y + 112, Width - 2 * pad, 26), "total" + i);
        }

        // Um "pacote" equivale a BlocksPerUnit blocos, ou a uma área
        private int UnitSize(int i) => i == (int)StoreItem.ClaimBlocks ? Math.Max(1, state.BlocksPerUnit) : 1;

        private int UnitLimit(int i) => Math.Min(MaxUnits, int.MaxValue / UnitSize(i));

        private long Cost(int i, int unitCount)
        {
            int quantity = unitCount * UnitSize(i);
            return i == (int)StoreItem.ClaimBlocks
                ? StoreRules.BlocksCost(quantity, state.BlocksPerUnit, state.PricePerUnit)
                : StoreRules.AreasCost(quantity, state.PriceByArea);
        }

        private bool ChangeUnits(int i, int delta)
        {
            int limit = state == null ? MaxUnits : UnitLimit(i);
            SetInput(i, Math.Clamp(units[i] + delta, 1, limit));
            return true;
        }

        private bool SetMax(int i)
        {
            if (state == null) return true;

            // Busca binária: maior quantidade que o saldo paga
            int low = 1, high = UnitLimit(i);
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (Cost(i, middle) <= gears) low = middle;
                else high = middle - 1;
            }
            SetInput(i, low);
            return true;
        }

        private void SetInput(int i, int value)
        {
            units[i] = value;
            updatingInput = true;
            SingleComposer.GetNumberInput("qty" + i).SetValue(value.ToString());
            updatingInput = false;
            SetStatus("", true);
            Refresh();
        }

        private void OnTyped(int i, string text)
        {
            if (updatingInput || SingleComposer == null) return;
            units[i] = int.TryParse(text, out int value) ? value : 0;
            SetStatus("", true);
            Refresh();
        }

        private bool Buy(StoreItem item)
        {
            int i = (int)item;
            if (!CanBuy(i)) return true;

            waiting = true;
            Refresh();
            channel.SendPacket(new StoreBuyRequest
            {
                Item = item,
                Quantity = units[i] * UnitSize(i),
                ExpectedCost = Cost(i, units[i])
            });
            return true;
        }

        private bool IsValidAmount(int i) => state != null && units[i] >= 1 && units[i] <= UnitLimit(i);

        private bool CanBuy(int i) => !waiting && IsValidAmount(i) && Cost(i, units[i]) <= gears;

        private void UpdateGears()
        {
            int current = StoreRules.CountGears(capi.World.Player);
            if (current == gears) return;
            gears = current;
            Refresh();
        }

        private void SetStatus(string text, bool success)
        {
            SingleComposer.GetDynamicText("status-ok").SetNewText(success ? text : "");
            SingleComposer.GetDynamicText("status-error").SetNewText(success ? "" : text);
        }

        private void Refresh()
        {
            if (SingleComposer == null) return;

            SetText("gears", Lang.Get("claimstore:balance", Format(gears)));
            for (int i = 0; i < units.Length; i++)
            {
                SingleComposer.GetButton("buy" + i).Enabled = CanBuy(i);
                if (state == null)
                {
                    SetText("price" + i, Lang.Get("claimstore:loading"));
                    continue;
                }

                bool blocks = i == (int)StoreItem.ClaimBlocks;
                SetText("limit" + i, Lang.Get("claimstore:limit", Format(blocks ? state.TotalBlocks : state.TotalAreas)));
                SetText("price" + i, blocks
                    ? Lang.Get("claimstore:blocks-price", Format(state.BlocksPerUnit), Format(state.PricePerUnit))
                    : Lang.Get("claimstore:areas-price", Format(state.PriceByArea)));
                SetText("total" + i, TotalText(i, blocks));
            }
        }

        private string TotalText(int i, bool blocks)
        {
            if (!IsValidAmount(i)) return Lang.Get("claimstore:invalid-amount", Format(UnitLimit(i)));

            long cost = Cost(i, units[i]);
            string total = Lang.Get(blocks ? "claimstore:blocks-total" : "claimstore:areas-total",
                Format((long)units[i] * UnitSize(i)), Format(cost));
            return cost <= gears ? total : total + " " + Lang.Get("claimstore:missing", Format(cost - gears));
        }

        private void SetText(string key, string text) => SingleComposer.GetDynamicText(key).SetNewText(text);

        private static string Format(long value) => value.ToString("N0");
    }
}
