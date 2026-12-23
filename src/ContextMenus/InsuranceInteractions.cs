using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using Diz.LanguageExtensions;
using Diz.Utils;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

public class InsuranceInteractions : ContextInteractions<EItemInfoButton>
{
    public InsuranceInteractions(System.IntPtr pointer) : base(pointer)
    {
    }

    public InsuranceInteractions(IEnumerable<Item> items, ItemUiContext uiContext, int playerRubles)
        : base(ClassInjector.DerivedConstructorPointer<InsuranceInteractions>())
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<ContextInteractions<EItemInfoButton>>(this, uiContext);
        _insurance = uiContext.Session.InsuranceCompany;
        _items = [.. items];
        _playerRubles = playerRubles;
    }

    private readonly InsuranceCompany _insurance;
    private readonly List<Item> _items;
    private List<InsuredItem> _insurableItems;
    private readonly Dictionary<string, int> _prices = [];
    private readonly int _playerRubles;

    public InsuranceInteractions(Item item, ItemUiContext uiContext, int playerRubles) : this([item], uiContext, playerRubles) { }

    public void LoadAsync(Action callback)
    {
        _insurableItems = [];
        foreach (var item in _items)
        {
            var insured = InsuredItem.FindOrCreate(item);
            AddIfInsurable(insured);
            foreach (var child in _insurance.GetFlattenChildren(insured))
            {
                AddIfInsurable(child);
            }
        }

        _insurance.GetInsurePriceAsync(_insurableItems.ToIl2CppList(), new Action<Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<InsuredItem>>(_ =>
        {
            foreach (var insurer in _insurance.Insurers)
            {
                int price = _insurableItems.Select(i => _insurance.InsureSummary[insurer.Id][i]).Where(s => s.Loaded).Sum(s => s.Amount);
                _prices[insurer.Id] = price;

                string priceColor = price > _playerRubles ? "#FF0000" : "#ADB8BC";

                string text = string.Format("<b><color=#C6C4B2>{0}</color> <color={1}>({2} ₽)</color></b>", insurer.LocalizedName, priceColor, price);

                base.AddDynamicInteraction(MakeInteractionId(insurer.Id), text, (Il2CppSystem.Action)(() => this.Insure(insurer.Id)), null, null, null);
            }

            if (!_insurance.Insurers.Any())
            {
                base.AddDynamicInteraction("UIFixesInsurerId:none", "None".Localized(), null, null, null, null);
            }

            callback();
        }));
    }

    private void AddIfInsurable(InsuredItem item)
    {
        if (_insurance.ItemTypeAvailableForInsurance(item) && !_insurance.InsuredItems.Contains(item) && !_insurableItems.Contains(item))
        {
            _insurableItems.Add(item);
        }
    }

    private void Insure(string insurerId)
    {
        _insurance.SelectedInsurerId = insurerId;
        _insurance.InsureItems(_insurableItems.ToIl2CppList(), (Callback)(Action<IResult>)(result => { }));
    }

    public IResult GetButtonInteraction(string interactionId)
    {
        string traderId = interactionId.Split(':')[1];
        if (traderId == "none" || !_prices.ContainsKey(traderId))
        {
            return new FailedResult("No insurers?", 0);
        }

        if (_prices[traderId] > _playerRubles)
        {
            return new FailedResult("ragfair/Not enough money", 0);
        }

        return SuccessfulResult.New;
    }

    public override Il2CppSystem.Collections.Generic.IEnumerable<EItemInfoButton> AllInteractions
    {
        get { return new Il2CppSystem.Collections.Generic.List<EItemInfoButton>(); }
    }

    public override void ExecuteInteractionInternal(EItemInfoButton interaction)
    {
    }

    public override bool IsActive(EItemInfoButton button)
    {
        return false;
    }

    public override IResult IsInteractive(EItemInfoButton button)
    {
        return new FailedResult("No insurers?", 0);
    }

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