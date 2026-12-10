using UnityEngine;
public class ShopSlot
{
    public ShopItemType Type { get; }
    public BlockDefinition Block { get; }
    public PassiveItemDefinition Passive { get; }
    public ActiveItemDefinition Active { get; }
    public int Price { get; }
    public int Value { get; }
    public bool IsSold { get; private set; }

    public ShopSlot(BlockDefinition block, int price, int value = 0)
    {
        Type = block.targetWeapon != null ? ShopItemType.Weapon : ShopItemType.Block;
        Block = block;
        Price = price;
        Value = value;
    }

    public ShopSlot(PassiveItemDefinition passive, int price)
    {
        Type = ShopItemType.Passive;
        Passive = passive;
        Price = price;
    }

    public ShopSlot(ActiveItemDefinition active, int price)
    {
        Type = ShopItemType.Active;
        Active = active;
        Price = price;
    }

    public ShopSlot(int price, int gridSize)
    {
        Type = ShopItemType.MemoryExpansion;
        Price = price;
        Value = gridSize;
    }

    public void MarkSold() => IsSold = true;
    public void SetSold(bool sold) => IsSold = sold;

    public string GetDisplayName() => Type switch
    {
        ShopItemType.Block =>
            Block.hasValue ? $"{Block.displayText}{Value}" : Block.displayText,
        ShopItemType.Weapon => string.IsNullOrWhiteSpace(Block.targetWeapon.displayText)
            ? Block.targetWeapon.weaponName
            : Block.targetWeapon.displayText,
        ShopItemType.Passive => Passive.itemName,
        ShopItemType.Active => Active.itemName,
        ShopItemType.MemoryExpansion => $"MEM {Value}x{Value}",
        _ => "???"
    };
    public Sprite GetIcon()
    {
        return Type switch
        {
            ShopItemType.Block => Block.icon,
            ShopItemType.Weapon => Block.targetWeapon.icon != null
                ? Block.targetWeapon.icon
                : Block.icon,

            ShopItemType.Passive =>
                Passive.icon,
            ShopItemType.Active => Active.icon,

            _ => null
        };
    }
}
