from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_social_awareness_exposes_world_and_social_stimulus_categories():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["Greeting, Farewell, CallAttention", "LoudSound, NearbyImpact, NearMiss",
                  "SuspiciousMovement, VehicleHorn, WeatherShift, PetApproach, Conversation"]:
        assert token in source


def test_reaction_profiles_support_priority_intensity_distance_and_cooldowns():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["profileId", "int priority", "minimumIntensity", "maximumDistance",
                  "focusDurationSeconds", "cooldownSeconds", "requireTarget", "clearFocusOnEnd"]:
        assert token in source


def test_social_driver_initializes_from_unified_motion_router():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    assert "AurexCharacterMotionStateRouter" in source
    assert "public void Initialize(AurexCharacterMotionStateRouter motionRouter)" in source


def test_social_profiles_can_be_registered_and_removed_at_runtime():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["RegisterProfile(", "UnregisterProfile(", "profiles = expanded", "profiles = reduced"]:
        assert token in source


def test_profile_removal_resets_cooldown_indices_to_avoid_profile_mismatch():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    assert "profiles = reduced;\n            nextAllowedTimes = new float[0];\n            ResizeCooldowns();" in source


def test_social_reaction_accepts_transform_or_world_point_stimuli():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["TryReact(string profileId, Transform target", "TryReactAt(string profileId, Vector3 worldPoint)",
                  "TryReactInternal", "router.SetLookPoint(point)", "router.SetLookTarget(target)"]:
        assert token in source


def test_social_reaction_checks_intensity_target_range_and_per_profile_cooldown():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["profile.minimumIntensity", "profile.requireTarget", "nextAllowedTimes[index]",
                  "profile.maximumDistance", "Time.time < nextAllowedTimes[index]"]:
        assert token in source


def test_social_reaction_respects_priority_and_does_not_interrupt_important_conversation():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["conversationPriority", "profile.priority <= conversationPriority",
                  "profile.priority < activeProfile.priority", "if (conversationActive) EndConversation()"]:
        assert token in source


def test_social_reaction_routes_attention_and_optional_gesture():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["profile.lookAtStimulus", "router.PlayGesture(profile.gesture",
                  "preferredArmIndex", "onReactionStarted.Invoke"]:
        assert token in source


def test_quick_reaction_helpers_cover_sound_impact_and_greeting():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["ReactToLoudSound(", "ReactToNearbyImpact(", "ReactToGreeting(",
                  "loudSoundProfileId", "nearbyImpactProfileId", "greetingProfileId"]:
        assert token in source


def test_conversation_begins_by_focusing_partner_and_entering_interaction_state():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["BeginConversation(Transform partner)", "router.SetInteracting(true)",
                  "router.SetLookTarget(partner)", "onConversationStarted.Invoke()"]:
        assert token in source


def test_conversation_turn_switches_between_listening_and_speaking_gestures():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["SetConversationTurn(bool playerCharacterSpeaking)", "listeningGesture",
                  "speakingGesture", "onConversationTurnChanged.Invoke(characterSpeaking)"]:
        assert token in source


def test_conversation_end_clears_partner_and_releases_interaction_lock():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["EndConversation()", "conversationPartner = null", "router.SetInteracting(false)",
                  "router.ClearLookTarget()", "onConversationFinished.Invoke()"]:
        assert token in source


def test_timed_reactions_finish_and_restore_look_focus():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["activeUntil", "private void Update()", "FinishReaction()",
                  "clearFocusOnEnd", "onReactionFinished.Invoke(type)"]:
        assert token in source


def test_awareness_can_be_disabled_and_cleans_up_reaction_and_conversation():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["SetAwarenessEnabled(bool enabled)", "if (conversationActive) EndConversation()",
                  "if (activeProfile != null) FinishReaction()", "private void OnDisable()"]:
        assert token in source


def test_social_awareness_builder_integration_is_present_once_in_patch():
    patch = (ROOT / "Patches" / "Batch31_Builder_SocialAwareness_Integration.patch").read_text(encoding="utf-8")
    assert patch.count("socialAwareness.Initialize(motionRouter)") == 1
    assert "AurexCharacterSocialAwarenessDriver" in patch


def test_all_twenty_nine_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 29
    assert len(set(guids)) == 29
