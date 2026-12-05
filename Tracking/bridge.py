"""DigiPhant camera -> local Unity UDP bridge. Run with --help for setup options.

StudentWork copy of DigiPhantStarter/Tracking/bridge.py (starter commit 4e6dab5),
extended with MediaPipe's gesture recognizer. Each performer gets a seventh
channel, ThumbsGesture: 0.5 for one thumbs up, 1 for two, -1 for thumbs down,
and an eighth, HeadShift: the nose's sideways offset from the shoulders' midpoint,
in shoulder widths (positive towards the image's right, like Lean).
"""
import argparse
import contextlib
import errno
import itertools
import json
import math
from pathlib import Path
import socket
import time

FEATURES = ('LeftHandHeight', 'RightHandHeight', 'LeftFootLift', 'RightFootLift', 'Lean', 'ArmSpread', 'ThumbsGesture', 'HeadShift')
MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/latest/pose_landmarker_full.task'
GESTURE_MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/gesture_recognizer/gesture_recognizer/float16/latest/gesture_recognizer.task'
STARTER_TRACKING = Path(__file__).resolve().parent.parent / 'DigiPhantStarter' / 'Tracking'


def extract_features(landmarks, upper_body_only=False):
    """Body-relative image measurements; Unity subtracts the calibrated neutral pose."""
    def xy(i):
        p = landmarks[i]
        return p.x, p.y
    def quality(indices):
        return min(min(landmarks[i].visibility, landmarks[i].presence) for i in indices)
    if upper_body_only:
        ls, rs = xy(11), xy(12)
        shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
        scale = max(math.dist(ls, rs), .03)
        left = (shoulder[1] - xy(15)[1]) / scale
        right = (shoulder[1] - xy(16)[1]) / scale
        # Shoulder tilt replaces hip-relative lean; leg channels use hand heights.
        raw = [left, right, left, right, (ls[1] - rs[1]) / scale,
               abs(xy(15)[0] - xy(16)[0]) / (2 * scale)]
        groups = [[11, 12, 15], [11, 12, 16], [11, 12, 15],
                  [11, 12, 16], [11, 12], [11, 12, 15, 16]]
        return shoulder, [max(-3, min(3, v)) for v in raw], [quality(g) for g in groups]
    ls, rs, lh, rh = (xy(i) for i in (11, 12, 23, 24))
    shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
    hip = ((lh[0] + rh[0]) / 2, (lh[1] + rh[1]) / 2)
    scale = max(math.dist(shoulder, hip), .03)
    base = [11, 12, 23, 24]
    groups = [base + [15], base + [16], base + [27], base + [28], base, base + [15, 16]]
    raw = [(shoulder[1] - xy(15)[1]) / scale,
           (shoulder[1] - xy(16)[1]) / scale,
           (hip[1] - xy(27)[1]) / scale,
           (hip[1] - xy(28)[1]) / scale,
           (shoulder[0] - hip[0]) / scale,
           abs(xy(15)[0] - xy(16)[0]) / (2 * scale)]
    return hip, [max(-3, min(3, v)) for v in raw], [quality(g) for g in groups]


def head_shift(landmarks):
    """(value, confidence) for HeadShift: nose x minus the shoulders' midpoint x, in shoulder widths.

    Works the same with or without the lower body in view. Positive is towards the image's right,
    the same direction as a positive Lean."""
    nose, ls, rs = landmarks[0], landmarks[11], landmarks[12]
    width = max(math.dist((ls.x, ls.y), (rs.x, rs.y)), .03)
    value = (nose.x - (ls.x + rs.x) / 2) / width
    confidence = min(min(p.visibility, p.presence) for p in (nose, ls, rs))
    return max(-3, min(3, value)), confidence


def body_scale(landmarks):
    """Rough body size in image units, used to decide how far a hand may be from its wrist."""
    def xy(i):
        return landmarks[i].x, landmarks[i].y
    ls, rs, lh, rh = (xy(i) for i in (11, 12, 23, 24))
    shoulder = ((ls[0] + rs[0]) / 2, (ls[1] + rs[1]) / 2)
    hip = ((lh[0] + rh[0]) / 2, (lh[1] + rh[1]) / 2)
    return max(math.dist(ls, rs), math.dist(shoulder, hip), .03)


def assign_hands(bodies, hands, reach=.6):
    """Give each detected hand to the body whose pose wrist is nearest.

    bodies: list of (left_wrist_xy, right_wrist_xy, scale); hands: list of wrist xy.
    Greedy by distance; each pose wrist takes at most one hand, and a hand farther
    than reach * scale from every wrist belongs to nobody (e.g. a bystander).
    Returns {hand_index: body_index}.
    """
    pairs = []
    for b, (left, right, scale) in enumerate(bodies):
        for side, wrist in enumerate((left, right)):
            for h, hand in enumerate(hands):
                d = math.dist(wrist, hand)
                if d <= reach * scale:
                    pairs.append((d, b, side, h))
    pairs.sort()
    used_wrists, result = set(), {}
    for _, b, side, h in pairs:
        if h in result or (b, side) in used_wrists:
            continue
        result[h] = b
        used_wrists.add((b, side))
    return result


def thumbs_value(gestures):
    """Map one performer's recognized hand gestures to the ThumbsGesture channel."""
    up, down = gestures.count('Thumb_Up'), gestures.count('Thumb_Down')
    if up and down:
        return 0.0  # Contradictory: stop rather than guess.
    if up >= 2:
        return 1.0  # Run.
    if up == 1:
        return .5   # Walk.
    if down:
        return -1.0  # Backward.
    return 0.0


class GestureHold:
    """Keep a performer's last thumbs value briefly so single-frame misses do not stall the elephant."""
    def __init__(self, hold_seconds=.3):
        self.hold_seconds = hold_seconds
        self.last = {}

    def reset(self):
        self.last.clear()

    def update(self, slot, value, now):
        if value != 0:
            self.last[slot] = (value, now)
            return value
        previous = self.last.get(slot)
        if previous is not None and now - previous[1] <= self.hold_seconds:
            return previous[0]
        self.last.pop(slot, None)
        return 0.0


def download(url, path, label):
    import urllib.request
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix('.download')
    print(f'Downloading the official MediaPipe {label} model...')
    urllib.request.urlretrieve(url, temporary)
    temporary.replace(path)


class PerformerTracker:
    """Small-group nearest-position assignment with ambiguity rejection.

    This is not biometric identity. Crossings/long occlusions may need manual reset.
    """
    def __init__(self, count, max_distance=.20):
        if count not in (1, 2, 3, 4):
            raise ValueError("Choose 1, 2, 3, or 4 people")
        self.count = count
        self.max_distance = max_distance
        self.positions = None

    def reset(self):
        self.positions = None

    def assign(self, centers):
        if self.positions is None:
            if len(centers) < self.count:
                return {}
            order = sorted(range(len(centers)), key=lambda i: centers[i][0])[:self.count]
            self.positions = [centers[i] for i in order]
            return {slot + 1: index for slot, index in enumerate(order)}
        candidates = []
        for assignment in itertools.product(range(-1, len(centers)), repeat=self.count):
            used = [i for i in assignment if i >= 0]
            if len(set(used)) != len(used):
                continue
            distances = [math.dist(self.positions[s], centers[i]) for s, i in enumerate(assignment) if i >= 0]
            if any(d > self.max_distance for d in distances):
                continue
            candidates.append((-len(used), sum(distances), assignment))
        candidates.sort()
        best = candidates[0]
        # Avoid arbitrary role swaps when two assignments are almost equally plausible.
        if len(candidates) > 1 and candidates[1][0] == best[0] and candidates[1][1] - best[1] < .015:
            return {}
        result = {s + 1: i for s, i in enumerate(best[2]) if i >= 0}
        for slot, index in result.items():
            self.positions[slot - 1] = centers[index]
        return result


def zone_bounds(count, overlap=.08):
    """Equal vertical strips of the (unmirrored) camera image, one per performer, left to right.

    Returns (core_lo, core_hi, crop_lo, crop_hi) per zone in normalized x. A body belongs to the
    zone whose core holds its center; the crop adds `overlap` on each side so arms reaching
    across a boundary stay in view of that zone's detector."""
    zones = []
    for k in range(count):
        lo, hi = k / count, (k + 1) / count
        zones.append((lo, hi, max(0., lo - overlap), min(1., hi + overlap)))
    return zones


def pick_in_zone(centers, lo, hi):
    """Index of the center inside [lo, hi) nearest the zone's middle, or None."""
    middle = (lo + hi) / 2
    inside = [i for i, c in enumerate(centers) if lo <= c[0] < hi or (hi == 1. and c[0] == 1.)]
    return min(inside, key=lambda i: abs(centers[i][0] - middle)) if inside else None


def to_full_frame(landmarks, crop_lo, crop_hi):
    """Map landmarks detected in an x-crop back to normalized full-frame coordinates."""
    from types import SimpleNamespace
    width = crop_hi - crop_lo
    return [SimpleNamespace(x=crop_lo + p.x * width, y=p.y, z=p.z,
                            visibility=p.visibility, presence=p.presence) for p in landmarks]


def requested_count(data):
    """Validate Unity's local count request without changing tracking on bad input."""
    try:
        value = json.loads(data)
        if isinstance(value, dict) and value.get('version') == 1:
            count = value.get('performerCount')
            if type(count) is int and 1 <= count <= 4:
                return count
    except (ValueError, UnicodeError):
        pass
    return None


def encode_preview(frame, cv2):
    """Fit one low-latency JPEG into a local UDP datagram, preserving aspect ratio."""
    height, width = frame.shape[:2]
    scale = min(320 / width, 240 / height)
    preview = cv2.resize(frame, (max(1, round(width * scale)), max(1, round(height * scale))))
    # Stay below macOS's commonly configured 9216-byte UDP send limit.
    # JPEG size depends on scene detail, so reduce quality and then dimensions.
    for _ in range(4):
        for quality in (65, 45, 25):
            ok, encoded = cv2.imencode('.jpg', preview, [cv2.IMWRITE_JPEG_QUALITY, quality])
            if ok and len(encoded) <= 8000:
                return encoded.tobytes()
        h, w = preview.shape[:2]
        preview = cv2.resize(preview, (max(1, w // 2), max(1, h // 2)))
    return None


def open_working_camera(cv2, preferred, max_index=4, attempts=20):
    """Open the preferred camera, falling back to others when it delivers no frames
    (e.g. an iPhone Continuity Camera listed first but not streaming)."""
    for index in [preferred] + [i for i in range(max_index) if i != preferred]:
        camera = cv2.VideoCapture(index)
        if camera.isOpened():
            for _ in range(attempts):
                if camera.read()[0]:
                    if index != preferred:
                        print(f'Camera {preferred} gave no frames; using camera {index}.')
                    return camera
                time.sleep(.1)
        camera.release()
    return None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--people', type=int, choices=(1, 2, 3, 4), default=3)
    parser.add_argument('--no-window', action='store_true', help='Preview is displayed inside Unity instead')
    parser.add_argument('--upper-body-only', action='store_true', help='Use shoulders and hands; feet and hips may be out of frame')
    parser.add_argument('--zones', action='store_true',
                        help='Split the camera image into one vertical strip per person and detect each strip on its own')
    parser.add_argument('--zone-overlap', type=float, default=.08,
                        help='Extra image width each strip detector sees on both sides (0-0.25)')
    parser.add_argument('--camera', type=int, default=0)
    parser.add_argument('--port', type=int, default=5055)
    parser.add_argument('--model', type=Path, default=STARTER_TRACKING / 'pose_landmarker_full.task')
    parser.add_argument('--gesture-model', type=Path, default=Path(__file__).resolve().parent / 'gesture_recognizer.task')
    parser.add_argument('--gesture-score', type=float, default=.5, help='Minimum gesture score to count a thumbs up/down')
    parser.add_argument('--gesture-hold', type=float, default=.3, help='Seconds a thumbs value survives missed frames')
    parser.add_argument('--download-model', action='store_true', help='Download the official models if missing')
    args = parser.parse_args()
    if not 0 <= args.zone_overlap <= .25:
        parser.error('--zone-overlap must be between 0 and 0.25')
    if not 1024 <= args.port <= 65533:
        parser.error('--port must be between 1024 and 65533')
    for path, url, label in ((args.model, MODEL_URL, 'pose'), (args.gesture_model, GESTURE_MODEL_URL, 'gesture')):
        if not path.exists():
            if not args.download_model:
                parser.error(f'{label.capitalize()} model missing. Run again with --download-model (internet required).')
            download(url, path, label)
    import cv2
    import mediapipe as mp
    import numpy as np
    from mediapipe.tasks import python
    from mediapipe.tasks.python import vision

    options = vision.PoseLandmarkerOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.model)),
        running_mode=vision.RunningMode.VIDEO, num_poses=4,
        min_pose_detection_confidence=.5, min_pose_presence_confidence=.5,
        min_tracking_confidence=.5)
    gesture_options = vision.GestureRecognizerOptions(
        base_options=python.BaseOptions(model_asset_path=str(args.gesture_model)),
        running_mode=vision.RunningMode.VIDEO, num_hands=8,
        min_hand_detection_confidence=.5, min_hand_presence_confidence=.5,
        min_tracking_confidence=.5)
    hold = GestureHold(args.gesture_hold)
    tracker = PerformerTracker(args.people)
    camera = open_working_camera(cv2, args.camera)
    if camera is None:
        raise SystemExit('No camera delivered frames. Check camera permission.')
    sender = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        sender.bind(('127.0.0.1', args.port + 1))
        sender.setblocking(False)
    except OSError:
        camera.release()
        sender.close()
        raise SystemExit('Another camera bridge is already running. Close its preview with Q first.')
    edges = [(11, 12), (11, 23), (12, 24), (23, 24), (11, 13), (13, 15),
             (12, 14), (14, 16), (23, 25), (25, 27), (24, 26), (26, 28),
             (27, 29), (29, 31), (27, 31), (28, 30), (30, 32), (28, 32),
             (0, 7), (0, 8), (7, 11), (8, 12)]
    colors = [(100, 230, 100), (255, 180, 80), (100, 160, 255), (220, 100, 230)]
    previous_timestamp = -1
    last_preview = 0.0
    if args.zones:
        print('Zoned tracking: each person stands in their own strip. The preview is mirrored; P1 is the rightmost strip in it.')
    else:
        print('Stand side by side, all visible. The preview is mirrored; IDs start right-to-left in it.')
    print('R: reset identities (then recalibrate in Unity). Q: quit.')
    try:
        with contextlib.ExitStack() as models:
            detector = models.enter_context(vision.PoseLandmarker.create_from_options(options))
            # One detector per strip (VIDEO mode keeps per-detector tracking state); at most 4 people.
            zone_detectors = []
            if args.zones:
                zone_options = vision.PoseLandmarkerOptions(
                    base_options=python.BaseOptions(model_asset_path=str(args.model)),
                    running_mode=vision.RunningMode.VIDEO, num_poses=2,
                    min_pose_detection_confidence=.5, min_pose_presence_confidence=.5,
                    min_tracking_confidence=.5)
                zone_detectors = [models.enter_context(vision.PoseLandmarker.create_from_options(zone_options))
                                  for _ in range(4)]
            recognizer = models.enter_context(vision.GestureRecognizer.create_from_options(gesture_options))
            while True:
                for _ in range(32):
                    try:
                        data, address = sender.recvfrom(1024)
                    except BlockingIOError:
                        break
                    if address == ('127.0.0.1', args.port):
                        try:
                            command = json.loads(data)
                            if isinstance(command, dict) and command.get('version') == 1:
                                upper = command.get('upperBodyOnly')
                                if type(upper) is bool and upper != args.upper_body_only:
                                    args.upper_body_only = upper
                                    tracker.reset()
                                    hold.reset()
                                    print('Movement mode changed. Set neutral pose in Unity.')
                                if command.get('reset') is True:
                                    tracker.reset()
                                    hold.reset()
                        except (ValueError, UnicodeError):
                            pass
                    count = requested_count(data) if address == ('127.0.0.1', args.port) else None
                    if count is not None and count != args.people:
                        args.people = count
                        tracker = PerformerTracker(count)
                        hold.reset()
                        print(f'Unity selected {count} people. Reassigning; set neutral pose in Unity.')
                ok, frame = camera.read()
                if not ok:
                    raise RuntimeError('Camera stopped delivering frames.')
                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                timestamp = max(previous_timestamp + 1, time.monotonic_ns() // 1_000_000)
                previous_timestamp = timestamp
                image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
                gesture_result = recognizer.recognize_for_video(image, timestamp)
                observations = []
                zone_slots = {}
                if args.zones:
                    # Each strip's detector sees only its strip (plus overlap) and claims at most one body,
                    # the one whose center is inside the strip and nearest its middle. Slot = strip.
                    w_px = rgb.shape[1]
                    all_bodies = []
                    for k, (lo, hi, crop_lo, crop_hi) in enumerate(zone_bounds(args.people, args.zone_overlap)):
                        a, b = int(round(crop_lo * w_px)), int(round(crop_hi * w_px))
                        crop_lo, crop_hi = a / w_px, b / w_px
                        crop = mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(rgb[:, a:b]))
                        found = []
                        for raw in zone_detectors[k].detect_for_video(crop, timestamp).pose_landmarks:
                            landmarks = to_full_frame(raw, crop_lo, crop_hi)
                            all_bodies.append(landmarks)
                            center, values, confidence = extract_features(landmarks, args.upper_body_only)
                            if confidence[4] >= .5:
                                found.append((center, values, confidence, landmarks))
                        pick = pick_in_zone([f[0] for f in found], lo, hi)
                        if pick is not None:
                            zone_slots[k + 1] = len(observations)
                            observations.append(found[pick])
                    pose_landmarks = all_bodies
                else:
                    result = detector.detect_for_video(image, timestamp)
                    pose_landmarks = result.pose_landmarks
                    for landmarks in result.pose_landmarks:
                        center, values, confidence = extract_features(landmarks, args.upper_body_only)
                        if confidence[4] >= .5:
                            observations.append((center, values, confidence, landmarks))
                # Recognized hands: (wrist xy, gesture name or None).
                hands = []
                for hand_landmarks, categories in zip(gesture_result.hand_landmarks, gesture_result.gestures):
                    best = categories[0] if categories else None
                    name = best.category_name if best is not None and best.score >= args.gesture_score else None
                    hands.append(((hand_landmarks[0].x, hand_landmarks[0].y), name))
                owners = assign_hands([((o[3][15].x, o[3][15].y), (o[3][16].x, o[3][16].y), body_scale(o[3]))
                                       for o in observations], [h[0] for h in hands])
                assignments = zone_slots if args.zones else tracker.assign([o[0] for o in observations])
                now = time.monotonic()
                for slot, i in assignments.items():
                    gestures = [hands[h][1] for h, b in owners.items() if b == i]
                    thumbs = hold.update(slot, thumbs_value(gestures), now)
                    landmarks = observations[i][3]
                    shoulders = min(min(landmarks[k].visibility, landmarks[k].presence) for k in (11, 12))
                    head, head_confidence = head_shift(landmarks)
                    observations[i] = (observations[i][0], observations[i][1] + [thumbs, head],
                                       observations[i][2] + [shoulders, head_confidence], landmarks)
                packet = {'version': 1, 'performerCount': args.people, 'upperBodyOnly': args.upper_body_only, 'people': [dict(slot=slot, values=observations[i][1], confidence=observations[i][2])
                                                 for slot, i in assignments.items()]}
                sender.sendto(json.dumps(packet, allow_nan=False).encode(), ('127.0.0.1', args.port))
                h, w = frame.shape[:2]
                # Mirror the preview like a mirror, so leaning or moving right appears on the right.
                # Detection above used the unmirrored frame, so x coordinates are flipped when drawing.
                frame = cv2.flip(frame, 1)
                # Draw every detection, even while waiting for the full group or
                # rejecting an ambiguous identity. Only assigned bodies drive Unity.
                slots = {id(observations[i][3]): slot for slot, i in assignments.items()}
                thickness = max(2, round(max(w / 320, h / 240) * 2))
                radius = max(3, round(thickness * 1.5))
                for landmarks in pose_landmarks:
                    slot = slots.get(id(landmarks))
                    color = colors[slot - 1] if slot is not None else (180, 180, 180)
                    points = {}
                    for index, landmark in enumerate(landmarks):
                        if (min(landmark.visibility, landmark.presence) >= .5
                                and math.isfinite(landmark.x) and math.isfinite(landmark.y)
                                and 0 <= landmark.x <= 1 and 0 <= landmark.y <= 1):
                            points[index] = (min(w - 1, int((1 - landmark.x) * w)),
                                             min(h - 1, int(landmark.y * h)))
                    for a, b in edges:
                        if a in points and b in points:
                            cv2.line(frame, points[a], points[b], (20, 20, 20), thickness + 2, cv2.LINE_AA)
                            cv2.line(frame, points[a], points[b], color, thickness, cv2.LINE_AA)
                    for point in points.values():
                        cv2.circle(frame, point, radius + 1, (20, 20, 20), -1, cv2.LINE_AA)
                        cv2.circle(frame, point, radius, color, -1, cv2.LINE_AA)
                    anchor = points.get(11, next(iter(points.values()), None))
                    if anchor is not None:
                        label = f'P{slot}' if slot is not None else 'Unassigned'
                        if slot is not None:
                            # Show the ThumbsGesture value sent to Unity, to confirm hands reach this performer.
                            thumbs = observations[assignments[slot]][1][-1]
                            label += ' ' + {1.0: 'RUN', .5: 'WALK', -1.0: 'BACK'}.get(thumbs, 'stop')
                        font_scale = max(.6, thickness * .3)
                        cv2.putText(frame, label, anchor, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    (20, 20, 20), thickness + 2, cv2.LINE_AA)
                        cv2.putText(frame, label, anchor, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    color, thickness, cv2.LINE_AA)
                for (hx, hy), name in hands:
                    if name in ('Thumb_Up', 'Thumb_Down'):
                        point = (min(w - 1, max(0, int((1 - hx) * w))), min(h - 1, max(0, int(hy * h))))
                        text = 'THUMB UP' if name == 'Thumb_Up' else 'THUMB DOWN'
                        font_scale = max(.6, thickness * .3)
                        cv2.putText(frame, text, point, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    (20, 20, 20), thickness + 2, cv2.LINE_AA)
                        cv2.putText(frame, text, point, cv2.FONT_HERSHEY_SIMPLEX, font_scale,
                                    (80, 220, 255), thickness, cv2.LINE_AA)
                message = f'{len(assignments)}/{args.people} assigned' if args.no_window else f'{len(assignments)}/{args.people} assigned | R: reassign | Q: quit'
                if args.zones:
                    # Strip dividers, mirrored like the preview. P1 is the leftmost strip in camera
                    # coordinates, which is the rightmost in the mirrored preview.
                    for k, (lo, hi, _, _) in enumerate(zone_bounds(args.people, args.zone_overlap)):
                        if k:
                            x = int((1 - lo) * w)
                            cv2.line(frame, (x, 0), (x, h - 1), (255, 255, 255), 2, cv2.LINE_AA)
                        x = int((1 - (lo + hi) / 2) * w)
                        label = f'P{k + 1}'
                        color = colors[k] if k + 1 in assignments else (180, 180, 180)
                        cv2.putText(frame, label, (x - 20, h - 20), cv2.FONT_HERSHEY_SIMPLEX, 1.2, (20, 20, 20), 6, cv2.LINE_AA)
                        cv2.putText(frame, label, (x - 20, h - 20), cv2.FONT_HERSHEY_SIMPLEX, 1.2, color, 3, cv2.LINE_AA)
                elif tracker.positions is None:
                    message = f'Waiting for {args.people} visible people' if args.no_window else f'Stand side by side: waiting for {args.people} visible people | Q: quit'
                cv2.putText(frame, message, (12, 26), cv2.FONT_HERSHEY_SIMPLEX, .55, (255, 255, 255), 2)
                if now - last_preview >= .1:
                    jpeg = encode_preview(frame, cv2)
                    if jpeg is not None:
                        try:
                            sender.sendto(jpeg, ('127.0.0.1', args.port + 2))
                        except OSError as error:
                            # A dropped preview must not stop performer tracking.
                            if error.errno not in (errno.EMSGSIZE, errno.EAGAIN, errno.EWOULDBLOCK, errno.ENOBUFS):
                                raise
                    last_preview = now
                if not args.no_window:
                    cv2.imshow('DigiPhant tracking (mirrored)', frame)
                key = (cv2.waitKey(1) & 0xff) if not args.no_window else -1
                if key == ord('q'):
                    break
                if key == ord('r'):
                    tracker.reset()
    finally:
        sender.sendto(b'{"version":1,"people":[]}', ('127.0.0.1', args.port))
        sender.close()
        camera.release()
        cv2.destroyAllWindows()


if __name__ == '__main__':
    main()
