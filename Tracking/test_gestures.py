import unittest
from bridge import GestureHold, assign_hands, thumbs_value


class ThumbsValueTests(unittest.TestCase):
    def test_mapping(self):
        self.assertEqual(thumbs_value([]), 0)
        self.assertEqual(thumbs_value([None, 'Open_Palm']), 0)
        self.assertEqual(thumbs_value(['Thumb_Up']), .5)
        self.assertEqual(thumbs_value(['Thumb_Up', None]), .5)
        self.assertEqual(thumbs_value(['Thumb_Up', 'Thumb_Up']), 1)
        self.assertEqual(thumbs_value(['Thumb_Down']), -1)
        self.assertEqual(thumbs_value(['Thumb_Down', 'Thumb_Down']), -1)
        self.assertEqual(thumbs_value(['Thumb_Up', 'Thumb_Down']), 0)


class AssignHandsTests(unittest.TestCase):
    def test_hands_go_to_nearest_wrist(self):
        bodies = [((.2, .5), (.3, .5), .2), ((.7, .5), (.8, .5), .2)]
        hands = [(.79, .5), (.21, .51), (.31, .49)]
        self.assertEqual(assign_hands(bodies, hands), {0: 1, 1: 0, 2: 0})

    def test_each_wrist_takes_one_hand(self):
        bodies = [((.2, .5), (.3, .5), .2)]
        self.assertEqual(assign_hands(bodies, [(.2, .5), (.2, .51), (.3, .5)]), {0: 0, 2: 0})

    def test_far_hand_belongs_to_nobody(self):
        bodies = [((.2, .5), (.3, .5), .1)]
        self.assertEqual(assign_hands(bodies, [(.9, .5)]), {})
        self.assertEqual(assign_hands([], [(.5, .5)]), {})


class GestureHoldTests(unittest.TestCase):
    def test_short_dropouts_are_bridged(self):
        hold = GestureHold(.3)
        self.assertEqual(hold.update(1, .5, 0.0), .5)
        self.assertEqual(hold.update(1, 0, .2), .5)
        self.assertEqual(hold.update(1, 0, .4), 0)
        self.assertEqual(hold.update(1, 0, .45), 0)

    def test_new_gesture_replaces_held_one_and_slots_are_separate(self):
        hold = GestureHold(.3)
        hold.update(1, .5, 0.0)
        self.assertEqual(hold.update(1, -1, .1), -1)
        self.assertEqual(hold.update(2, 0, .1), 0)
        hold.reset()
        self.assertEqual(hold.update(1, 0, .15), 0)


if __name__ == '__main__':
    unittest.main()
