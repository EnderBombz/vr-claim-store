using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ClaimStore.src
{
    public class ClaimStoreClient : ModSystem
    {
        private const string HotkeyCode = "claimstore";

        private ICoreClientAPI capi;
        private IClientNetworkChannel channel;
        private GuiDialogClaimStore dialog;

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

        public override void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            channel = api.Network.RegisterChannel(StoreRules.ChannelName)
                .RegisterMessageType<StoreStateRequest>()
                .RegisterMessageType<StoreBuyRequest>()
                .RegisterMessageType<StoreState>()
                .RegisterMessageType<StoreOpenWindow>()
                .SetMessageHandler<StoreState>(state => dialog?.OnState(state))
                .SetMessageHandler<StoreOpenWindow>(_ => OpenStore());

            // Avisa o servidor de que este jogador tem a janela instalada
            api.Event.LevelFinalize += () =>
            {
                if (channel.Connected) channel.SendPacket(new StoreStateRequest());
            };

            api.Input.RegisterHotKey(HotkeyCode, Lang.Get("claimstore:hotkey"), GlKeys.L, HotkeyType.GUIOrOtherControls, ctrlPressed: true);
            api.Input.SetHotKeyHandler(HotkeyCode, _ => ToggleStore());

            api.ChatCommands.Create("claimstore")
                .WithDescription(Lang.Get("claimstore:hotkey"))
                .HandleWith(_ => { ToggleStore(); return TextCommandResult.Success(); });
        }

        private bool ToggleStore()
        {
            if (!channel.Connected)
            {
                capi.ShowChatMessage(Lang.Get("claimstore:not-on-server"));
                return true;
            }

            if (dialog != null && dialog.IsOpened()) dialog.TryClose();
            else OpenStore();
            return true;
        }

        private void OpenStore()
        {
            dialog ??= new GuiDialogClaimStore(capi, channel, HotkeyCode);
            if (!dialog.IsOpened()) dialog.TryOpen();
        }

        public override void Dispose()
        {
            dialog?.Dispose();
            dialog = null;
        }
    }
}
