using System;
using System.Collections.Generic;
using System.Text;

namespace FozzysModChecker
{
    public sealed class ActionReader
    {
        public const string Repeats = "Repeated action", Strange = "Unknown game action";
        public const int Limit = 30, Seconds = 3;

        public static readonly string[] Actions = (
            "ActivateClaimVFX ActivateTeleportVFX ActivateTrigger_RPC AddPartyMembers ApplyBehaviorRPC ApplyChargeToolRPC ApplyCollectItemRPC " +
            "ApplyDepositCurrencyRPC ApplyDestinationRPC ApplyEnemyHitPlayerRPC ApplyGrantPlayerShieldRPC ApplyHitRPC ApplyJumpRPC ApplyPlayerActionRPC " +
            "ApplyPlayerRevivedRPC ApplyRecycleItemRPC ApplyRecycleScanItemRPC ApplySeedExtractorStateRPC ApplyShiftEndRPC ApplyShiftStartRPC ApplyStateRPC " +
            "ApplyTargetRPC ArcadeGame_JoinGameData_RPC ArmShelfCreatedRPC AttachEntityRPC BroadcastHandprint BroadcastScoreboardPage BroadcastStartingProgression " +
            "ChangeDoorState ChangeFixedWeatherRPC ChangeTimeOfDayRPC CheckFriendStatusRequestRPC CheckFriendStatusResponseRPC CosmeticCritterRPC CreateItemRPC " +
            "CreateItemsRPC DestroyItemRPC DistillItemRPC DropBoard_RPC DroppedByPlayer EnableNonCosmeticHandItemRPC EntityEnteredDropZoneRPC FireBallistaRPC " +
            "FriendButtonPressedRPC FriendButtonUnpressedRPC FriendRequestCompletedRPC FunctionalPieceStateChangeRPC GrabBallRPC GrabbedByPlayer GrabBoard_RPC " +
            "GrabEntityRPC GuardianLaunchPlayer GuardianRequestEject HitRCVehicleRPC InitializeRoom_RPC InitTimersMasterRPC JoinWithItemsRPC LaunchBallRPC " +
            "LoadSharedBlocksMapRPC NotifyClientsFriendRequestReadyRPC NotifyNoPartyToMerge NotifyPartyGameModeChanged NotifyPartyMerging OnHandTapRPC " +
            "OnIngredientAdd OwnershipRequestDenied OwnershipRequested PartyFormedSuccessfully PartyMemberIsAboutToGroupJoin PassCheckpoint_RPC " +
            "PieceCreatedByShelfRPC PieceDestroyedRPC PieceDroppedRPC PieceEnteredDropZoneRPC PieceGrabbedRPC PiecePlacedRPC PlayerEnterBuilderRPC " +
            "PlayerHitByWaterBalloonRPC PlayerLeftParty PlayerLeftZoneRPC PlayerStateChangeRPC PlayerTouchedLavaRPC PlayerTouchedRefreshWaterRPC PlotClaimedRPC " +
            "PromotionBotActivePlayerRequestRPC PromotionBotActivePlayerResponseRPC ProximityStateRPC RaceBeginCountdown_RPC RaceEnded_RPC " +
            "RaceLockInParticipants_RPC RefreshDriverNickName_RPC RefreshShiftCreditRPC RemoteActivateGhost RemoteActivateTeleport RemoteCritterActorReleased " +
            "RemoteCrittersActorGrabbedby RemoteElevatorButtonPress RemoteEntranceDoorState RemotePlayerCaught RemotePlayerSeen RemoteReceivedCritterEvent " +
            "RemoteSingleDoorState RemoteSpawnCreature RemoteUpdateCritterData RemoteUpdatePlayerCrittersActorData ReportLocalPlayerHitRPC " +
            "RequestApplySeedExtractorStateRPC RequestAttachEntityRPC RequestBlocksTerminalControlRPC RequestChargeToolRPC RequestClaimEntityRPC " +
            "RequestCollectItemRPC RequestCreateItemInHandRPC RequestCurrentOwnerFromAuthorityRPC RequestDataInitialization RequestDepositCurrencyRPC " +
            "RequestDropPieceRPC RequestFailedRPC RequestFireProjectileRPC RequestFortuneRPC RequestFunctionalPieceStateChangeRPC RequestGrabBallRPC " +
            "RequestGrabEntityRPC RequestGrabPieceRPC RequestGrantPlayerShieldRPC RequestHitRPC RequestLaunchBallRPC RequestPartyGameMode RequestPlacePieceRPC " +
            "RequestPlayerActionRPC RequestRaceStart_RPC RequestResetGameRPC RequestRoomInitialization_RPC RequestSetBallPositionRPC RequestSetGameStateRPC " +
            "RequestSetTeamRPC RequestShelfSelectionRPC RequestShiftEnd RequestSnapEntityRPC RequestStateRPC RequestSyncTriggerHistory_RPC " +
            "RequestTerminalControlStatusChange_RPC RequestThrowBallRPC RequestThrowEntityRPC RequestTimerToggleRPC RequestTrigger_RPC RequestZoneStateRPC " +
            "RespawnItemRPC RoomMapUpdated_RPC RPC_ArtilleryMessage RPC_BatteryMessage RPC_BroadcastRoundComplete RPC_BroadcastSubCosmeticSignal RPC_BroadcastTag " +
            "RPC_HideAllCosmetics RPC_InitializeNoobMaterial RPC_PlayDrum RPC_PlayGeodeEffect RPC_PlayHandTap RPC_PlaySelfOnlyInstrument RPC_PlaySplashEffect " +
            "RPC_PullableSwitchMessage RPC_ReportHit RPC_ReportSlingshotHit RPC_ReportTag RPC_RequestCosmetics RPC_RequestPress RPC_SetCollectionCycleIndex " +
            "RPC_Synchronize RPC_UpdateCosmeticsWithCollectablesPacked RPC_UpdateCosmeticsWithTryonPacked RPC_UpdateQuestScore RPC_UpdateRankedInfo " +
            "RPCWorldShareable SendMothershipIdRPC SendOnGrabRPC SendOnReleaseRPC SendOnTapRPC SendScoresToLateJoinerRPC SendTableDataRPC " +
            "SentientCorePerformJumpRPC SetBlocksTerminalDriverRPC SetGameStateRPC SetOwnershipFromMasterClient SetResetButtonRPC SetRestrictBallToTeam " +
            "SetRoomMap_RPC SetScoreRPC SetTeamRPC SetTerminalControlStatus_RPC SetVelocity SharedTableEventRPC ShelfSelectionChangedRPC ShowSlamEffect " +
            "ShowSlapEffects SIAuthorityToClientRPC SIClientToAuthorityRPC SIClientToClientRPC SnapEntityRPC SpawnSodaBubbleRPC StartBuildTableRPC " +
            "StationNoLongerActiveRPC SyncTriggerCounts_RPC SyncTriggerHistory_RPC TeleportBallRPC ThrowBallRPC ThrowEntityRPC TimerToggledMasterRPC " +
            "ToolPurchaseStationRequestRPC ToolPurchaseStationResponseRPC ToolPurchaseV2_RPC ToolSnapRequestUpgradeRPC TransferOwnershipFromToRPC " +
            "TriggerAttractAnimRPC TriggerNewFortuneRPC TriggerUpdateFortuneRPC UnloadMap_RPC UpdateFlagColorRPC UpdateScreen_RPC UpgradeToolRemoteRPC " +
            "ValidateLocalPlayerWaterBalloonHitRPC VerifyPartyMember WhackAMoleButtonPressed").Split(' ');
        static readonly HashSet<string> Known = new HashSet<string>(Actions);

        sealed class Tally { public int Now, For, Top; }
        readonly Dictionary<string, Tally> counts = new Dictionary<string, Tally>();
        public readonly Dictionary<string, int> Unknown = new Dictionary<string, int>();

        public static bool IsKnown(string action) { return Known.Contains(action); }

        public static string Title(string action)
        {
            var sb = new StringBuilder();
            foreach (string word in action.Split('_'))
            {
                string w = word.EndsWith("RPC", StringComparison.Ordinal) ? word.Substring(0, word.Length - 3) : word;
                if (w.Length > 0 && sb.Length > 0) sb.Append(' ');
                for (int i = 0; i < w.Length; i++)
                {
                    if (i > 0 && char.IsUpper(w[i]) && char.IsLower(w[i - 1])) sb.Append(' ');
                    sb.Append(w[i]);
                }
            }
            return Clean.Text(sb.ToString(), 32);
        }

        public void Hit(string action)
        {
            if (string.IsNullOrEmpty(action)) return;
            if (!Known.Contains(action)) { int n; Unknown.TryGetValue(action, out n); if (n > 0 || Unknown.Count < 12) Unknown[action] = n + 1; return; }
            Tally t;
            if (!counts.TryGetValue(action, out t)) counts[action] = t = new Tally();
            t.Now++;
        }

        public void Second(List<Detection> found)
        {
            foreach (var kv in counts)
            {
                var t = kv.Value;
                t.For = t.Now > Limit ? t.For + 1 : 0; t.Top = Math.Max(t.Top, t.Now); t.Now = 0;
                if (t.For >= Seconds) found.Add(Signatures.Odd(Repeats + ": " + Title(kv.Key), "Did this up to " + t.Top + " times a second for " + Seconds + " seconds. Nobody can do that by hand"));
            }
        }
    }

    public sealed class ChannelReader
    {
        public static readonly string[] Names = { "Room message spam", "Cosmetic message spam", "Custom map message spam", "Game signal spam", "Digging spam", "Ownership request spam" };
        readonly int[] now = new int[6], lasted = new int[6], top = new int[6];

        static int Of(byte code)
        {
            if (code == 3) return 0;
            if (code == 176 || code == 199) return 1;
            if (code == 180) return 2;
            if (code == 177 || code == 186) return 3;
            if (code >= 101 && code <= 106) return 4;
            return code == 209 || code == 210 || code == 212 ? 5 : -1;
        }

        public void Hit(byte code) { int i = Of(code); if (i >= 0) now[i]++; }

        public void Second(List<Detection> found)
        {
            for (int i = 0; i < now.Length; i++)
            {
                lasted[i] = now[i] > (i == 2 || i == 4 ? 100 : 40) ? lasted[i] + 1 : 0; top[i] = Math.Max(top[i], now[i]); now[i] = 0;
                if (lasted[i] >= 3) found.Add(Signatures.Odd(Names[i], "Sent up to " + top[i] + " of these messages a second for 3 seconds. Lag and spam mods do that"));
            }
        }
    }

    public sealed class TamperReader
    {
        public const string Bypasser = "Mod checker bypass", Eraser = "Erases other players' mods", Framer = "Puts fake mods on players", Editor = "Edits other players' info", FakeList = "Fake mod list";
        public const string Kick = "Kick message", Spawner = "Spawns as someone else", VoiceCrash = "Voice crash";
        public static readonly string[] All = { Bypasser, Eraser, Framer, Editor, FakeList, Kick, Spawner, VoiceCrash };
        public const int TooMany = 15, VoiceLimit = 20;

        int voice, voiceFor;
        public int Bypassed, Erased, Framed, Edited, Kicks, Spawned;

        public void Own(int wiped) { if (wiped >= 2) Bypassed = Math.Max(Bypassed, wiped); }
        public void Other(int wiped, int planted, int rest) { if (wiped > 0) Erased++; if (planted > 0) Framed++; if (wiped + planted == 0 && rest > 0) Edited++; }
        public void Voice() { voice++; }

        static Detection Sure(string name, string reason) { return new Detection { Severity = Severity.Cheat, Name = name, Reason = reason }; }

        public void Second(List<Detection> found)
        {
            voiceFor = voice > VoiceLimit ? voiceFor + 1 : 0; voice = 0;
            if (Bypassed > 0) found.Add(Sure(Bypasser, "Erased " + Bypassed + " mod names from themselves in one go. That is how ii's Stupid Menu hides from mod checkers. The erased names are still listed here"));
            if (Erased > 0) found.Add(Sure(Eraser, "Erased the mod names of another player. Only a mod can do that. Your checker keeps the names anyway"));
            if (Framed > 0) found.Add(Sure(Framer, "Put mod names on another player to make them look like a cheater. Those fake names are ignored"));
            if (Edited > 0) found.Add(Signatures.Odd(Editor, "Changed the game info of another player. The normal game does not do that"));
            if (Kicks > 0) found.Add(Sure(Kick, "Sent a message that throws players out of the room"));
            if (Spawned > 0) found.Add(Sure(Spawner, "Spawned an object in another player's name without being the host"));
            if (voiceFor >= 2) found.Add(Signatures.Odd(VoiceCrash, "Restarted their voice over " + VoiceLimit + " times a second. Voice crash mods do that"));
        }
    }
}