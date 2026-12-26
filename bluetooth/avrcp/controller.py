# SPDX-License-Identifier: GPL-3.0-or-later
"""Transport adapter for a live, caller-owned Bumble AVRCP controller."""
import asyncio

from bumble import avc, avrcp

Key = avc.PassThroughFrame.OperationId
Status = avrcp.PlayStatus
Accepted = avc.ResponseFrame.ResponseCode.ACCEPTED

# Next/Previous are track changes. Forward/Back mean a short seek gesture.
KEYS = {
    "Play": Key.PLAY,
    "Pause": Key.PAUSE,
    "Next": Key.FORWARD,
    "Previous": Key.BACKWARD,
    "Forward": Key.FAST_FORWARD,
    "Back": Key.REWIND,
}


class Transport:
    def __init__(self, protocol: avrcp.Protocol, timeout: float = 2.0):
        self.protocol = protocol
        self.timeout = timeout
        self._lock = asyncio.Lock()

    async def _edge(self, key, down):
        response = await asyncio.wait_for(
            self.protocol.send_key_event(key, down), self.timeout
        )
        return response.response == Accepted

    async def status(self):
        result = await asyncio.wait_for(self.protocol.get_play_status(), self.timeout)
        return result.play_status

    async def execute(self, command: str, hold: float = 0.35) -> bool:
        """One request, no retries. Acknowledgment alone does not prove playback."""
        async with self._lock:
            if command == "Toggle":
                state = await self.status()
                if state not in (Status.PLAYING, Status.PAUSED):
                    return False
                command = "Pause" if state == Status.PLAYING else "Play"
            key = KEYS.get(command)
            if key is None:
                return False
            if not await self._edge(key, True):
                return False
            try:
                if command in ("Forward", "Back"):
                    await asyncio.sleep(min(max(hold, 0.05), 1.0))
            finally:
                released = await self._edge(key, False)
            return released
