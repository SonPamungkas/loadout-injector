using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine.UI;

namespace LoadoutInjector;

public static class MenuRefs
{
	public static readonly AccessTools.FieldRef<LoadoutSelector, List<WeaponSelector>> WeaponSelectors = AccessTools.FieldRefAccess<LoadoutSelector, List<WeaponSelector>>("weaponSelectors");

	
	public static readonly AccessTools.FieldRef<WeaponManager, Aircraft> AircraftOf = AccessTools.FieldRefAccess<WeaponManager, Aircraft>("aircraft");

	public static readonly AccessTools.FieldRef<LoadoutSelector, FactionHQ> SelectorHQ = AccessTools.FieldRefAccess<LoadoutSelector, FactionHQ>("hq");

	public static readonly AccessTools.FieldRef<LoadoutSelector, Airbase> SelectorAirbase = AccessTools.FieldRefAccess<LoadoutSelector, Airbase>("airbase");

	public static readonly AccessTools.FieldRef<LoadoutSelector, Slider> LoadoutFuelSlider = AccessTools.FieldRefAccess<LoadoutSelector, Slider>("fuelLevel");

	public static readonly AccessTools.FieldRef<AircraftSelectionMenu, Aircraft> PreviewAircraft = AccessTools.FieldRefAccess<AircraftSelectionMenu, Aircraft>("previewAircraft");

	public static readonly AccessTools.FieldRef<AircraftSelectionMenu, LoadoutSelector> LoadoutSelector = AccessTools.FieldRefAccess<AircraftSelectionMenu, LoadoutSelector>("loadoutSelector");

	
	public static readonly AccessTools.FieldRef<AircraftSelectionMenu, Slider> MenuFuelSlider = AccessTools.FieldRefAccess<AircraftSelectionMenu, Slider>("fuelLevel");

	public static readonly Action<AircraftSelectionMenu> OnChange = AccessTools.MethodDelegate<Action<AircraftSelectionMenu>>(AccessTools.Method(typeof(AircraftSelectionMenu), "AircraftSelectionMenu_OnChange"));

	public static readonly Action<UnitCargo> UpdateAmmo = AccessTools.MethodDelegate<Action<UnitCargo>>(AccessTools.Method(typeof(UnitCargo), "UpdateAmmo"));
}
