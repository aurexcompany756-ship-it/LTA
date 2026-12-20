from pathlib import Path
import math
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def sub(a, b):
    return tuple(x - y for x, y in zip(a, b))


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


def mul(a, k):
    return tuple(x * k for x in a)


def norm(v):
    return math.sqrt(dot(v, v))


def unit(v):
    n = norm(v)
    if n < 1e-9:
        return None
    return mul(v, 1.0 / n)


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1],
            a[2] * b[0] - a[0] * b[2],
            a[0] * b[1] - a[1] * b[0])


def solve_elbow(shoulder, elbow, hand, requested, hint):
    upper = norm(sub(shoulder, elbow))
    lower = norm(sub(elbow, hand))
    if upper < .001 or lower < .001:
        return None
    delta = sub(requested, shoulder)
    requested_distance = norm(delta)
    if requested_distance < .0001:
        return None
    axis = unit(delta)
    maximum = upper + lower - .005
    minimum = min(abs(upper - lower) + .005, maximum)
    distance = min(max(requested_distance, minimum), maximum)
    clamped_target = add(shoulder, mul(axis, distance))
    bend = sub(hint, shoulder)
    bend = sub(bend, mul(axis, dot(bend, axis)))
    if dot(bend, bend) < 1e-6:
        bend = sub(elbow, shoulder)
        bend = sub(bend, mul(axis, dot(bend, axis)))
    if dot(bend, bend) < 1e-6:
        bend = cross(axis, (0.0, 1.0, 0.0))
        if dot(bend, bend) < 1e-6:
            bend = cross(axis, (1.0, 0.0, 0.0))
    bend = unit(bend)
    if bend is None:
        return None
    cosine = (upper * upper + distance * distance - lower * lower) / (2 * upper * distance)
    cosine = min(1.0, max(-1.0, cosine))
    sine = math.sqrt(max(0.0, 1.0 - cosine * cosine))
    solved_elbow = add(shoulder, add(mul(axis, cosine * upper), mul(bend, sine * upper)))
    return solved_elbow, clamped_target, upper, lower


def test_presence_driver_exposes_social_and_look_apis():
    s = read("AurexCharacterPresenceDriver.cs")
    for token in ["SetLookTarget", "SetLookPoint", "ClearLookTarget", "PlayGesture",
                  "Greeting", "Nod", "Deny", "Point", "UsePhone", "Shrug",
                  "Celebrate", "Apology", "SetTension01", "SetReachBusy"]:
        assert token in s


def test_reach_math_is_bounded_and_uses_elbow_plane():
    s = read("AurexCharacterReachMath.cs")
    assert "TrySolveElbow" in s
    assert "upperLength + lowerLength - 0.005f" in s
    assert "Vector3.Cross(axis, Vector3.up)" in s
    assert "Vector3.Dot" in s


def test_reach_driver_supports_transform_and_point_targets_and_restore():
    s = read("AurexCharacterReachDriver.cs")
    for token in ["BeginReach(Transform target", "BeginReachPoint(Vector3 worldPoint",
                  "EndReach()", "CancelReachImmediately()", "RestorePose", "AurexCharacterReachMath.TrySolveElbow"]:
        assert token in s


def test_interaction_bridge_provides_begin_complete_cancel():
    s = read("AurexCharacterInteractionBridge.cs")
    for token in ["BeginInteraction", "BeginInteractionAt", "CompleteInteraction", "CancelInteraction"]:
        assert token in s


def test_builder_patch_initializes_all_three_components():
    patch = (ROOT / "Patches" / "Batch31_to_CharacterBatch32_Initialize.patch").read_text(encoding="utf-8")
    assert "CombineStaticDetails();" in patch
    assert "AurexCharacterPresenceDriver" in patch
    assert "AurexCharacterReachDriver" in patch
    assert "AurexCharacterInteractionBridge" in patch


def test_two_bone_solution_keeps_bone_lengths_for_reachable_point():
    result = solve_elbow((0, 0, 0), (0.3, 0.0, 0.0), (0.6, 0, 0), (0.36, 0.35, 0), (0.3, 0, 0))
    assert result is not None
    joint, target, upper, lower = result
    assert abs(norm(sub(joint, (0, 0, 0))) - upper) < 1e-6
    assert abs(norm(sub(joint, target)) - lower) < 1e-6


def test_unreachable_target_is_clamped_to_arm_reach():
    result = solve_elbow((0, 0, 0), (0.3, 0, 0), (0.6, 0, 0), (4, 0, 0), (0.2, 0.2, 0))
    assert result is not None
    _, target, upper, lower = result
    assert norm(target) <= upper + lower
    assert norm(target) >= abs(upper - lower)


def test_parallel_elbow_hint_has_fallback_plane():
    result = solve_elbow((0, 0, 0), (0.3, 0, 0), (0.6, 0, 0), (0.3, 0.45, 0), (0.8, 0, 0))
    assert result is not None
    joint, _, _, _ = result
    assert all(math.isfinite(v) for v in joint)


def test_meta_guids_are_unique_and_well_formed():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(guids) == 27
    assert len(set(guids)) == 27
