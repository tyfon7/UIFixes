using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using Diz.Utils;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Il2Cpp;

namespace UIFixes;

public class InsuranceInteractions : EmptyContextInteractions
{
    private readonly InsuranceCompany _insurance;
    private readonly List<Item> _items;
    private readonly int _playerRubles;
    private Il2CppCollections.List<InsuredItem> _insurableItems;
    private readonly Dictionary<string, int> _prices = [];

    public InsuranceInteractions(IntPtr pointer) : base(pointer) { }

    public InsuranceInteractions(Item item, ItemUiContext uiContext, int playerRubles) : this([item], uiContext, playerRubles) { }

    public InsuranceInteractions(IEnumerable<Item> items, ItemUiContext uiContext, int playerRubles) : base(ClassInjector.DerivedConstructorPointer<InsuranceInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<EmptyContextInteractions>(this);

        _items = items.ToList();
        _insurance = uiContext.Session.InsuranceCompany;
        _playerRubles = playerRubles;
    }

    public void LoadAsync(Action callback)
    {
        IEnumerable<InsuredItem> insuranceItems = _items.Select(InsuredItem.FindOrCreate);

        _insurableItems = insuranceItems.SelectMany(_insurance.GetItemChildren)
            .SelectMany(_insurance.GetItemChildren)
            .Concat(insuranceItems)
            .Where(i => _insurance.ItemTypeAvailableForInsurance(i) && !_insurance.InsuredItems.Contains(i))
            .ToIl2CppList();

        _insurance.GetInsurePriceAsync(_insurableItems, _ =>
        {
            foreach (var insurer in _insurance.Insurers)
            {
                int price = _insurableItems.Select(i => _insurance.InsureSummary[insurer.Id][i]).Where(s => s.Loaded).Sum(s => s.Amount);
                _prices[insurer.Id] = price;

                string priceColor = price > _playerRubles ? "#FF0000" : "#ADB8BC";

                string text = string.Format("<b><color=#C6C4B2>{0}</color> <color={1}>({2} ₽)</color></b>", insurer.LocalizedName, priceColor, price);

                Action onClick = () => this.Insure(insurer.Id);
                base.AddDynamicInteraction(MakeInteractionId(insurer.Id), text, onClick);
            }

            callback();
        });
    }

    private void Insure(string insurerId)
    {
        _insurance.SelectedInsurerId = insurerId;
        _insurance.InsureItems(_insurableItems.ToIl2CppList(), result => { });
    }

    public IResult GetButtonInteraction(string interactionId)
    {
        string traderId = interactionId.Split(':')[1];
        if (_prices[traderId] > _playerRubles)
        {
            return new FailedResult("ragfair/Not enough money", 0);
        }

        return SuccessfulResult.New;
    }

    // public override bool IsActive(EInsurers button)
    // {
    //     return button == EInsurers.None && !_insurance.Insurers.Any();
    // }

    // public override IResult IsInteractive(EInsurers button)
    // {
    //     return new FailedResult("No insurers?", 0);
    // }

    public override bool HasInteractions => _insurance.Insurers.Any();

    public override bool HasIcons
    {
        get { return false; }
    }

    private static string MakeInteractionId(string traderId)
    {
        return "UIFixesInsurerId:" + traderId;
    }

    public static bool IsInsuranceInteractionId(string id)
    {
        return id.StartsWith("UIFixesInsurerId:");
    }
}

public static class InsuranceExtensions
{
    public static bool IsInsuranceInteraction(this DynamicContextInteraction interaction)
    {
        return interaction.Id.StartsWith("UIFixesInsurerId:");
    }
}