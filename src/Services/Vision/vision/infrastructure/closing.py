import ctypes
import errno
import platform
import struct
from dataclasses import dataclass

SET_DUMPABLE = 4
SET_NO_NEW_PRIVILEGES = 38
FILTER_MODE = 1
FILTER_ALL_THREADS = 1

LOAD = 0x20
JUMP_EQUAL = 0x15
JUMP_AT_LEAST = 0x35
RETURN = 0x06
NUMBER_OFFSET = 0
MACHINE_OFFSET = 4
ALLOW = 0x7FFF0000
REFUSE = 0x00050000 | errno.EACCES
KILL = 0x80000000


@dataclass(frozen=True, slots=True)
class Machine:
    mark: int
    seccomp: int
    refused: tuple[int, ...]
    other_calls_from: int | None = None


MACHINES = {
    "x86_64": Machine(0xC000003E, 317, (41, 53, 62, 101, 310, 311, 425), 0x40000000),
    "aarch64": Machine(0xC00000B7, 277, (117, 129, 198, 199, 270, 271, 425)),
}


class ClosingError(Exception):
    pass


class Program(ctypes.Structure):
    _fields_ = (("length", ctypes.c_ushort), ("steps", ctypes.c_char_p))


def hide_secrets() -> None:
    _control(SET_DUMPABLE, 0)


def close_network() -> None:
    machine = MACHINES[platform.machine()]
    steps = _create_steps(machine)
    program = Program(len(steps), b"".join(steps))
    _control(SET_NO_NEW_PRIVILEGES, 1)

    if _library().syscall(machine.seccomp, FILTER_MODE, FILTER_ALL_THREADS, ctypes.byref(program)) != 0:
        raise ClosingError(errno.errorcode.get(ctypes.get_errno(), "threads"))


def _create_steps(machine: Machine) -> list[bytes]:
    refusals = [_step(JUMP_EQUAL, call, 0, 1) + _step(RETURN, REFUSE) for call in machine.refused]

    if machine.other_calls_from is not None:
        refusals.append(_step(JUMP_AT_LEAST, machine.other_calls_from, 0, 1) + _step(RETURN, REFUSE))

    text = b"".join(
        [
            _step(LOAD, MACHINE_OFFSET),
            _step(JUMP_EQUAL, machine.mark, 1, 0),
            _step(RETURN, KILL),
            _step(LOAD, NUMBER_OFFSET),
            *refusals,
            _step(RETURN, ALLOW),
        ]
    )
    size = len(_step(RETURN, ALLOW))
    return [text[start : start + size] for start in range(0, len(text), size)]


def _step(code: int, value: int, when_true: int = 0, when_false: int = 0) -> bytes:
    return struct.pack("=HBBI", code, when_true, when_false, value)


def _library() -> ctypes.CDLL:
    return ctypes.CDLL(None, use_errno=True)


def _control(option: int, value: int) -> None:
    if _library().prctl(option, ctypes.c_ulong(value), 0, 0, 0) != 0:
        raise ClosingError(errno.errorcode[ctypes.get_errno()])
