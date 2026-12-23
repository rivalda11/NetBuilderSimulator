using NetBuilder.Core;

namespace NetBuilder.Gameplay
{
    public enum ItemType { PC, Switch, Bus, Terminator, Cable }

    public static class Items
    {
        public static ItemType From(NodeType type) =>
            type == NodeType.PC ? ItemType.PC : type == NodeType.Switch ? ItemType.Switch : ItemType.Bus;

        /// <summary>Nama untuk prompt dan pesan, misalnya "Ambil Kardus PC".</summary>
        public static string Name(ItemType item) => item switch
        {
            ItemType.PC => "Kardus PC",
            ItemType.Switch => "Kardus Switch",
            ItemType.Bus => "Kabel Backbone",
            ItemType.Terminator => "Terminator",
            _ => "Kabel UTP",
        };

        /// <summary>Tulisan pada kardus/label benda di gudang.</summary>
        public static string Tag(ItemType item) => item switch
        {
            ItemType.PC => "PC",
            ItemType.Switch => "SWITCH",
            ItemType.Bus => "BACKBONE",
            ItemType.Terminator => "Terminator",
            _ => "Kabel UTP",
        };
    }
}
