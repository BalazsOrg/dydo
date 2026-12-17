"""An independent reader of a .NET assembly's module MVID and MethodDef names (DYD-3403).

It parses the PE file and its ECMA-335 metadata tables with the standard library only, so the producer's
Cecil-based identity facts can be checked against something other than Cecil. It reads just enough of the
tables to reach the Module and MethodDef rows."""
import struct
import uuid

# Tag bits and member tables of the coded indexes the rows before MethodDef use (ECMA-335 II.24.2.6).
RESOLUTION_SCOPE = (2, (0x00, 0x1A, 0x23, 0x01))
TYPE_DEF_OR_REF = (2, (0x02, 0x01, 0x1B))


def _sections(raw, header):
    count, optional_size = struct.unpack_from('<H', raw, header + 6)[0], struct.unpack_from('<H', raw, header + 20)[0]
    optional = header + 24
    table = optional + optional_size
    return optional, [struct.unpack_from('<IIII', raw, table + 40 * index + 8) for index in range(count)]


def _offset(sections, rva):
    for virtual_size, address, raw_size, pointer in sections:
        if address <= rva < address + max(virtual_size, raw_size):
            return rva - address + pointer
    raise ValueError(f'RVA {rva:#x} is in no section')


def _streams(raw, root):
    if struct.unpack_from('<I', raw, root)[0] != 0x424A5342:
        raise ValueError('no CLI metadata root')
    length = struct.unpack_from('<I', raw, root + 12)[0]
    cursor = root + 16 + length + 2
    count = struct.unpack_from('<H', raw, cursor)[0]
    cursor += 2
    streams = {}
    for _ in range(count):
        offset, size = struct.unpack_from('<II', raw, cursor)
        end = raw.index(b'\0', cursor + 8)
        streams[raw[cursor + 8:end].decode('ascii')] = (root + offset, size)
        cursor = (end + 4) & ~3
    return streams


def read(path):
    """The module MVID, as .NET prints a Guid, and {MethodDef token: method name}."""
    raw = open(path, 'rb').read()
    header = struct.unpack_from('<I', raw, 0x3C)[0]
    optional, sections = _sections(raw, header)
    directories = optional + (96 if struct.unpack_from('<H', raw, optional)[0] == 0x10B else 112)
    cli = _offset(sections, struct.unpack_from('<I', raw, directories + 14 * 8)[0])
    streams = _streams(raw, _offset(sections, struct.unpack_from('<I', raw, cli + 8)[0]))
    tables, strings, guids = streams['#~'][0], streams['#Strings'][0], streams['#GUID'][0]
    heap_sizes = raw[tables + 6]
    valid = struct.unpack_from('<Q', raw, tables + 8)[0]
    present = [table for table in range(64) if valid >> table & 1]
    rows = dict(zip(present, struct.unpack_from(f'<{len(present)}I', raw, tables + 24)))
    cursor = tables + 24 + 4 * len(present)
    string_size, guid_size, blob_size = (4 if heap_sizes & flag else 2 for flag in (1, 2, 4))

    def index(table):
        return 4 if rows.get(table, 0) >= 1 << 16 else 2

    def coded(spec):
        bits, members = spec
        return 4 if max(rows.get(table, 0) for table in members) >= 1 << (16 - bits) else 2

    sizes = {0x00: 2 + string_size + 3 * guid_size,
             0x01: coded(RESOLUTION_SCOPE) + 2 * string_size,
             0x02: 4 + 2 * string_size + coded(TYPE_DEF_OR_REF) + index(0x04) + index(0x06),
             0x03: index(0x04), 0x04: 2 + string_size + blob_size, 0x05: index(0x06)}
    starts = {}
    for table in range(0x07):
        starts[table] = cursor
        cursor += sizes.get(table, 0) * rows.get(table, 0)

    def text(offset):
        start = strings + offset
        return raw[start:raw.index(b'\0', start)].decode('utf-8')

    def heap_index(at, size):
        return struct.unpack_from('<I' if size == 4 else '<H', raw, at)[0]

    mvid_index = heap_index(starts[0x00] + 2 + string_size, guid_size)
    mvid = str(uuid.UUID(bytes_le=raw[guids + 16 * (mvid_index - 1):guids + 16 * mvid_index]))
    method_row = 4 + 2 + 2 + string_size + blob_size + index(0x08)
    names = {0x06000000 | rid: text(heap_index(starts[0x06] + (rid - 1) * method_row + 8, string_size))
             for rid in range(1, rows.get(0x06, 0) + 1)}
    return mvid, names
