using ProtoBuf;

namespace ClaimStore.src
{
    public enum StoreItem
    {
        ClaimBlocks = 0,
        ClaimAreas = 1
    }

    /// <summary>Servidor → cliente: abre a janela da loja (comando /claimstore).</summary>
    [ProtoContract]
    public class StoreOpenWindow
    {
    }

    /// <summary>Cliente → servidor: pede preços e limites atuais. Também enviado ao entrar no mundo.</summary>
    [ProtoContract]
    public class StoreStateRequest
    {
    }

    /// <summary>Cliente → servidor: pedido de compra. O servidor sempre recalcula o preço.</summary>
    [ProtoContract]
    public class StoreBuyRequest
    {
        [ProtoMember(1)] public StoreItem Item;
        [ProtoMember(2)] public int Quantity;
        /// <summary>Preço mostrado ao jogador; se tiver mudado, a compra é recusada.</summary>
        [ProtoMember(3)] public long ExpectedCost;
    }

    /// <summary>Servidor → cliente: estado da loja e, após uma compra, o resultado.</summary>
    [ProtoContract]
    public class StoreState
    {
        [ProtoMember(1)] public int BlocksPerUnit;
        [ProtoMember(2)] public int PricePerUnit;
        [ProtoMember(3)] public int PriceByArea;
        [ProtoMember(4)] public long TotalBlocks;
        [ProtoMember(5)] public long TotalAreas;
        [ProtoMember(6)] public string Message;
        [ProtoMember(7)] public bool Success;
    }
}
