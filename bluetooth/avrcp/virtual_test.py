# SPDX-License-Identifier: GPL-3.0-or-later
"""Exercise the mod's command vocabulary against a second virtual BR/EDR peer."""
import asyncio
import sys
from pathlib import Path
from bumble import avc, avrcp
from bumble.core import PhysicalTransport
from bumble.testing.test_utils import TwoDevices
from controller import Transport, Key, Status


class Player(avrcp.Delegate):
    def __init__(self):
        super().__init__()
        self.events = []
        self.state = Status.PLAYING
        self.track = 1
        self.reject = False

    async def get_playback_status(self):
        return self.state

    async def on_key_event(self, key, pressed, data):
        if self.reject:
            raise avrcp.Delegate.AvcError(avc.ResponseFrame.ResponseCode.REJECTED)
        self.events.append((key, pressed))
        if pressed:
            if key == Key.PAUSE:
                self.state = Status.PAUSED
            elif key == Key.PLAY:
                self.state = Status.PLAYING
            elif key == Key.FORWARD:
                self.track += 1
            elif key == Key.BACKWARD:
                self.track -= 1


async def check_follow(remote, player):
    fixture = await asyncio.create_subprocess_exec(
        str(Path(__file__).with_name("FollowFixture.exe")),
        stdin=asyncio.subprocess.PIPE, stdout=asyncio.subprocess.PIPE,
    )
    async def sample(ms, audible, expected):
        state = await remote.status()
        fixture.stdin.write(f"{ms} {int(audible)} {state.name} {player.track}\n".encode())
        await fixture.stdin.drain()
        cmd = (await asyncio.wait_for(fixture.stdout.readline(), 3)).decode().strip()
        assert cmd == expected, (ms, cmd, expected)
        if cmd != "-":
            assert await remote.execute(cmd)
    try:
        await sample(0, True, "-")
        await sample(50, False, "-")
        await sample(350, False, "Pause")
        assert await remote.status() == Status.PAUSED
        await sample(500, False, "-")
        await sample(900, True, "Play")
        assert await remote.status() == Status.PLAYING
        await sample(950, True, "-")
        player.state = Status.PAUSED  # User manually pauses on the phone.
        await sample(1000, False, "-")
        await sample(1500, False, "-")
        await sample(2000, True, "-")
        assert await remote.status() == Status.PAUSED
    finally:
        fixture.stdin.close()
        code = await fixture.wait()
        assert code == 0, code
    print("PASS actual Follow.cs, automatic Pause, confirmed resume, manual pause preserved")


async def exercise():
    lab = TwoDevices()
    pc, phone = lab.devices
    for device in lab.devices:
        device.classic_enabled = True
        await device.power_on()
    outgoing, incoming = await asyncio.gather(
        pc.connect(phone.public_address, transport=PhysicalTransport.BR_EDR),
        phone.accept(pc.public_address),
    )
    assert outgoing.transport == incoming.transport == PhysicalTransport.BR_EDR
    player = Player()
    target = avrcp.Protocol(player)
    target.listen(phone)
    proto = avrcp.Protocol()
    await proto.connect(outgoing)
    remote = Transport(proto)
    assert await remote.status() == Status.PLAYING
    steps = [
        ("Pause", Key.PAUSE, Status.PAUSED, 1),
        ("Play", Key.PLAY, Status.PLAYING, 1),
        ("Next", Key.FORWARD, Status.PLAYING, 2),
        ("Previous", Key.BACKWARD, Status.PLAYING, 1),
        ("Toggle", Key.PAUSE, Status.PAUSED, 1),
        ("Toggle", Key.PLAY, Status.PLAYING, 1),
        ("Forward", Key.FAST_FORWARD, Status.PLAYING, 1),
        ("Back", Key.REWIND, Status.PLAYING, 1),
    ]
    for command, expected, state, track in steps:
        before = len(player.events)
        if sys.platform == "win32":
            from win_events import receive_test_event
            command = await receive_test_event(command)
        assert await remote.execute(command, hold=0.07)
        assert player.events[before:] == [(expected, True), (expected, False)]
        assert player.track == track and await remote.status() == state
        print("PASS", command, expected.name, state.name, track)
    if sys.platform == "win32":
        await check_follow(remote, player)
    count = len(player.events)
    player.reject = True
    assert not await remote.execute("Next")
    player.state = Status.ERROR
    assert not await remote.execute("Toggle")
    assert not await remote.execute("Repeat")
    assert len(player.events) == count
    print("PASS rejected request, unknown playback state and unsupported command")
    await outgoing.disconnect()


if __name__ == "__main__":
    asyncio.run(asyncio.wait_for(exercise(), 25))
