"""How much a running program takes: python -X utf8 scripts/measure.py <name or process id>... [--minutes 1]
Processor, memory, reading and writing of files, with the processes it starts, if they live longer than a tenth of a second. Only looks: starts nothing, stops nothing, needs no rights.
Reading is counted as the program asks for it, also when Windows gives it from memory: that is how the same file read again and again is seen.
The network is not seen here: Windows counts it only for the administrator. The program knows it itself, see docs/cost.md. Windows only."""
import argparse, ctypes, os, sys, time
from ctypes import wintypes as w

MB = 1 << 20


class Entry(ctypes.Structure):
    _fields_ = [('size', w.DWORD), ('usage', w.DWORD), ('id', w.DWORD), ('heap', ctypes.c_size_t), ('module', w.DWORD), ('threads', w.DWORD), ('parent', w.DWORD), ('priority', w.LONG), ('flags', w.DWORD), ('name', w.WCHAR * 260)]


class Counters(ctypes.Structure):
    _fields_ = [(name, ctypes.c_ulonglong) for name in ('reads', 'writes', 'others', 'read', 'written', 'other')]


class Memory(ctypes.Structure):
    _fields_ = [('size', w.DWORD), ('faults', w.DWORD)] + [(name, ctypes.c_size_t) for name in ('peak_set', 'set', 'peak_paged', 'paged', 'peak_pool', 'pool', 'pagefile', 'peak_pagefile', 'private')]


def kernel():
    k = ctypes.WinDLL('kernel32', use_last_error=True)
    k.OpenProcess.restype = k.CreateToolhelp32Snapshot.restype = w.HANDLE
    k.OpenProcess.argtypes = [w.DWORD, w.BOOL, w.DWORD]
    k.CloseHandle.argtypes = [w.HANDLE]
    for name in ('Process32FirstW', 'Process32NextW'): getattr(k, name).argtypes = [w.HANDLE, ctypes.POINTER(Entry)]
    k.GetProcessIoCounters.argtypes = [w.HANDLE, ctypes.POINTER(Counters)]
    k.GetProcessTimes.argtypes = [w.HANDLE] + [ctypes.POINTER(ctypes.c_ulonglong)] * 4
    k.K32GetProcessMemoryInfo.argtypes = [w.HANDLE, ctypes.POINTER(Memory), w.DWORD]
    return k


def processes(k):
    """id: (parent, name)"""
    shot, entry, found = k.CreateToolhelp32Snapshot(2, 0), Entry(size=ctypes.sizeof(Entry)), {}
    more = k.Process32FirstW(shot, ctypes.byref(entry))
    while more:
        found[entry.id] = (entry.parent, entry.name)
        more = k.Process32NextW(shot, ctypes.byref(entry))
    k.CloseHandle(shot)
    return found


def family(all_, top):
    """The process and everybody it has started. An id may be used again, so the caller also compares when they were born."""
    mine, grown = {top}, True
    while grown:
        more = {one for one, (parent, _) in all_.items() if parent in mine} - mine
        grown = bool(more)
        mine |= more
    return mine


def look(k, handle):
    """Born, processor seconds, private memory, read, written. An ended process keeps its counters while its handle is open."""
    born, ended, system, user = (ctypes.c_ulonglong() for _ in range(4))
    io, memory = Counters(), Memory(size=ctypes.sizeof(Memory))
    k.GetProcessTimes(handle, *map(ctypes.byref, (born, ended, system, user)))
    k.GetProcessIoCounters(handle, ctypes.byref(io))
    k.K32GetProcessMemoryInfo(handle, ctypes.byref(memory), memory.size)
    return born.value, (system.value + user.value) / 1e7, 0 if ended.value else memory.private, io.read, io.written


class Watched:
    def __init__(self, k, top, name):
        self.k, self.top, self.name, self.handles, self.first, self.last, self.memory, self.names = k, top, name, {}, {}, {}, [], {}

    def step(self, all_, start=False):
        for one in family(all_, self.top) - set(self.handles):
            if handle := self.k.OpenProcess(0x1000, False, one):
                now = look(self.k, handle)
                if one != self.top and self.top in self.last and now[0] < self.last[self.top][0]:  # Older than its parent: the id was used again.
                    self.k.CloseHandle(handle)
                    continue
                self.handles[one], self.names[one] = handle, all_[one][1]
                self.first[one] = now if start else (now[0], 0, 0, 0, 0)  # Born while we look: all of it counts.
        self.last = {one: look(self.k, handle) for one, handle in self.handles.items()}
        self.memory.append(sum(one[2] for one in self.last.values()))

    def spent(self, i): return sum(self.last[one][i] - self.first[one][i] for one in self.last)
    def readers(self):
        by = {}
        for one in self.last: by[self.names[one]] = by.get(self.names[one], 0) + self.last[one][3] - self.first[one][3]
        return sorted(by.items(), key=lambda pair: -pair[1])[:3]

    def alive(self): return self.last[self.top][2] > 0


def amount(value): return f'{value / MB:.1f}' if value < 100 * MB else f'{value / MB:.0f}'


def row(one, seconds):
    hour = 3600 / seconds
    began, ended, most = one.memory[0], one.memory[-1], max(one.memory)
    read, written = (amount(one.spent(i) * hour) for i in (3, 4))
    return f'| {one.name} | {one.spent(1) / seconds * 100:.2f} % ядра | {began / MB:.0f} → {ended / MB:.0f}, больше всего {most / MB:.0f} МБ | {read} МБ/ч | {written} МБ/ч | {len(one.handles)} |'


def main():
    words = argparse.ArgumentParser(description=__doc__)
    words.add_argument('programs', nargs='+')
    words.add_argument('--minutes', type=float, default=1)
    words = words.parse_args()
    if sys.platform != 'win32': sys.exit('только в Windows')
    k = kernel()
    all_, chosen = processes(k), []
    for asked in words.programs:
        same = [one for one, (_, name) in all_.items() if str(one) == asked or os.path.splitext(name)[0].lower() == os.path.splitext(asked)[0].lower()]
        same = [one for one in same if all_[one][0] not in same]  # Its own children are counted with it.
        if not same: sys.exit(f'не запущена: {asked}')
        chosen += [Watched(k, one, os.path.splitext(all_[one][1])[0]) for one in same]
    start = time.monotonic()
    for one in chosen:
        one.step(all_, start=True)
        if not one.handles: sys.exit(f'нет доступа: {one.name}')
    while (left := words.minutes * 60 - (time.monotonic() - start)) > 0:
        time.sleep(min(.1, left))
        all_ = processes(k)
        for one in chosen: one.step(all_)
    seconds = time.monotonic() - start
    print(f'Замер {seconds / 60:.1f} мин. Процессов – сколько всего видели, вместе с запущенными программой.\n')
    print('| Программа | Процессор | Память | Прочитано | Записано | Процессов |\n| --- | --- | --- | --- | --- | --- |')
    for one in chosen: print(row(one, seconds) + ('' if one.alive() else ' закрылась во время замера'))
    for one in chosen:
        if one.spent(3) / seconds * 3600 > 100 * MB: print(f'\n{one.name}, кто читал: ' + ', '.join(f'{name} {value / MB:.0f} МБ' for name, value in one.readers()))


if __name__ == '__main__': main()
