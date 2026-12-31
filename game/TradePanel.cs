using System;
using System.Collections.Generic;
using Crownless.Simulation;
using Crownless.Simulation.Trade;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Shows the merchant with all goods, supplies and prices. Every click exchanges an amount for gold.</summary>
public partial class TradePanel : PanelContainer
{
    private const float ButtonWidth = 88;
    private const float NumberWidth = 44;

    private readonly Dictionary<Resource, (Label Own, Label Other, Button Buy, Button Sell)> _wares = [];
    private Label _name = null!, _details = null!;

    public event Action<Resource>? BuyChosen;
    public event Action<Resource>? SellChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _details = Ui.AddLabel(rows);

        var table = new GridContainer { Columns = 5 };
        foreach (string title in new[] { L.T("Goods"), L.T("You"), L.T("Merchant"), "", "" }) Ui.AddLabel(table).Text = title;
        foreach (Resource resource in Merchant.Wares)
        {
            Ui.AddLabel(table).Text = Texts.Name(resource);
            Label own = AddNumber(table), other = AddNumber(table);
            Button buy = AddDeal(table), sell = AddDeal(table);
            buy.Pressed += () => BuyChosen?.Invoke(resource);
            sell.Pressed += () => SellChosen?.Invoke(resource);
            _wares[resource] = (own, other, buy, sell);
        }
        rows.AddChild(table);
        Visible = false;
    }

    public void ShowTrade(GameState game, Merchant? merchant)
    {
        Visible = merchant is not null;
        if (merchant is null) return;

        int gold = game.Stock[Resource.Gold], purse = merchant.Stock[Resource.Gold];
        _name.Text = $"{merchant.Person.Name}, {Texts.MerchantName(merchant.Person.IsFemale)}";
        _details.Text = (merchant.IsLeaving ? L.T("Moving on")
            : merchant.IsTrading ? L.F($"Stays for another {Texts.Days(game.Date.DaysUntil(merchant.LeavesTick))}")
            : L.T("On the way to the campfire")) + L.F($"\nGold: you {gold}, merchant {purse}");
        foreach ((Resource resource, (Label own, Label other, Button buy, Button sell)) in _wares)
        {
            Deal purchase = game.GetPurchase(merchant, resource), sale = game.GetSale(merchant, resource);
            own.Text = game.Stock[resource].ToString();
            other.Text = merchant.Stock[resource].ToString();
            buy.Text = purchase.Amount == 0 ? L.T("Buy") : L.F($"+{purchase.Amount} for {purchase.Price}");
            buy.Disabled = !merchant.IsTrading || purchase.Amount == 0 || purchase.Price > gold;
            buy.TooltipText = purchase.Amount == 0 ? L.T("The merchant has none of this.")
                : L.F($"Buy: {purchase.Amount} {Texts.Name(resource)} for {purchase.Price} gold");
            sell.Text = sale.Amount == 0 ? L.T("Sell") : L.F($"-{sale.Amount} for {sale.Price}");
            sell.Disabled = !merchant.IsTrading || sale.Amount == 0;
            sell.TooltipText = sale.Amount > 0 ? L.F($"Sell: {sale.Amount} {Texts.Name(resource)} for {sale.Price} gold")
                : game.Stock[resource] == 0 ? L.T("You have none of this.") : L.T("The merchant pays nothing for this any more.");
        }
        ResetSize();
    }

    private static Label AddNumber(Container parent)
    {
        Label label = Ui.AddLabel(parent);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.CustomMinimumSize = new Vector2(NumberWidth, 0);
        return label;
    }

    private static Button AddDeal(Container parent)
    {
        Button button = Ui.AddButton(parent, "");
        button.CustomMinimumSize = new Vector2(ButtonWidth, 0);
        return button;
    }
}
