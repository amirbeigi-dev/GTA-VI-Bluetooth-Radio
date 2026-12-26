# SPDX-License-Identifier: GPL-3.0-or-later
"""Opt-in Windows command reader. Only one reader may own each game event."""
import asyncio
from pathlib import Path
import win32event
import win32api
from controller import KEYS


class RadioEvents:
    def __init__(self):
        self.names = list(KEYS) + ["Toggle"]
        self.handles = []
        try:
            for name in self.names:
                handle = win32event.CreateEvent(None, False, False, rf"Local\GTAVI.Bluetooth.{name}.1")
                self.handles.append(handle)
                if win32api.GetLastError() == 183:
                    raise RuntimeError("An existing phone control reader is active")
        except BaseException:
            self.close()
            raise

    async def read(self):
        while True:
            index = win32event.WaitForMultipleObjects(self.handles, False, 0)
            if index != win32event.WAIT_TIMEOUT:
                return self.names[index - win32event.WAIT_OBJECT_0]
            await asyncio.sleep(0.015)

    def close(self):
        while self.handles:
            self.handles.pop().Close()


async def receive_test_event(name):
    events = RadioEvents()
    try:
        exe = Path(__file__).with_name("emit.exe")
        process = await asyncio.create_subprocess_exec(str(exe), name)
        if await process.wait():
            raise RuntimeError("Native event producer failed")
        return await asyncio.wait_for(events.read(), 1)
    finally:
        events.close()
