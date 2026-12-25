using System;
using System.Collections.Generic;
using UnityEngine;
using WhereKingdomsGrow.Core.Model;
using WhereKingdomsGrow.Core.Systems;
using WhereKingdomsGrow.Runtime.Profiles;

namespace WhereKingdomsGrow.Runtime.Contracts
{
    /// <summary>
    /// Metadata for a single save slot (-1 = AutoSave, 0..4 = Manual Slots 1..5).
    /// </summary>
    [Serializable]
    public sealed class SaveSlotInfo
    {
        public int SlotIndex;
        public bool Exists;
        public string SlotName;
        public string VillageName;
        public int Year;
        public Season Season;
        public int Population;
        public string SavedAtText;
    }

    /// <summary>
    /// Persisted user audio/camera/weather preferences managed by SettingsModalWidget.
    /// </summary>
    [Serializable]
    public sealed class UserSettingsData
    {
        public float MasterVolume = 1.0f;
        public float MusicVolume = 0.7f;
        public float AmbientVolume = 0.8f;
        public float SfxVolume = 0.9f;
        public float CameraPanMultiplier = 1.0f;
        public bool WeatherEffectsEnabled = true;

        public UserSettingsData Clone() => new UserSettingsData
        {
            MasterVolume = MasterVolume,
            MusicVolume = MusicVolume,
            AmbientVolume = AmbientVolume,
            SfxVolume = SfxVolume,
            CameraPanMultiplier = CameraPanMultiplier,
            WeatherEffectsEnabled = WeatherEffectsEnabled
        };
    }

    /// <summary>
    /// Read-only projection consumed by UI Agents (Assets/Scripts/Runtime/UI/**).
    /// Keeps UI decoupled from GameBootstrap, Camera, Placement, and Audio implementations.
    /// </summary>
    public interface IGameReadModel
    {
        WorldSimulation Sim { get; }
        int SelectedBuildingId { get; }
        int SelectedVillagerId { get; }
        bool IsFollowingVillager { get; }
        bool IsMuted { get; }
        bool HasSaveFile { get; }
        int DefaultSeed { get; }
        bool DefaultPeacefulMode { get; }
        string PlacementStatusText { get; }
        VisualRenderMode ActiveRenderMode { get; }
        Vector3 CameraFocusWorldPos { get; }
        UserSettingsData UserSettings { get; }
        IReadOnlyList<SaveSlotInfo> GetSaveSlots();
        Sprite GetBuildingIcon(BuildingType type);
    }

    /// <summary>
    /// Command bus invoked by UI Agents (Assets/Scripts/Runtime/UI/**) to trigger game actions.
    /// Owned by pm-coordinator; implemented by code-architect in GameBootstrap.
    /// </summary>
    public interface IGameCommandBus
    {
        void StartNewVillage(int seed, bool peacefulMode, bool showWelcome = false);
        bool SaveVillage();
        bool LoadVillage();
        bool SaveToSlot(int slotIndex, string customName = null);
        bool LoadFromSlot(int slotIndex);
        bool DeleteSaveSlot(int slotIndex);
        void SetTimeSpeed(float speed);
        void SetPeacefulMode(bool peaceful);
        void SetMuted(bool muted);
        void SetAutoAssignWorkers(bool enabled);
        void ToggleMilitiaRally();
        void BeginPlaceBuilding(BuildingType type);
        void BeginRoadBrush();
        void CancelTool();
        void AdjustBuildingWorkers(int buildingId, int delta);
        bool UpgradeBuilding(int buildingId, out string message);
        bool DemolishBuilding(int buildingId);
        void SelectAndFocusVillager(int villagerId, bool follow = false);
        void SelectAndFocusBuilding(int buildingId);
        void FocusCameraAtWorld(float wx, float wz);
        void ToggleFollowSelectedVillager();
        void ResolveActiveEvent(bool accept);
        bool ExecuteTradeOffer(int offerIndex);
        void SetRenderMode(VisualRenderMode mode);
        void ApplyUserSettings(UserSettingsData settings);
        void NotifyToast(string message);
        void QuitGame();
    }
}
