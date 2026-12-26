# SPDX-License-Identifier: GPL-3.0-or-later
"""Exercise the mod's command vocabulary against a second virtual BR/EDR peer."""
import asyncio
import sys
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
