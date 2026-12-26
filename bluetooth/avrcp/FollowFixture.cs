// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace BTRadio {
    // Drive the same decision logic as the installed receiver using a synthetic clock.
    static class FollowFixture {
        static void Main() {
            Follow.Test();
            var follow = new Follow();
            string line;
            while ((line = Console.ReadLine()) != null) {
                var sample = line.Split(' ');
                var result = follow.Step(long.Parse(sample[0]), true, sample[1] == "1",
                    sample[2] == "PLAYING", sample[2] == "PAUSED", 3, int.Parse(sample[3]));
                Console.WriteLine(result == Follow.Pause ? "Pause" : result == Follow.Play ? "Play" : "-");
            }
        }
    }
}
