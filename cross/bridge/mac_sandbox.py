"""Seatbelt boundary for the retained ChatGPT account and inference workers."""
import json
import os
from pathlib import Path
import struct
import sys


def quoted(value):
    value = str(value)
    if any(ord(c) < 32 or ord(c) == 127 for c in value):
        raise ValueError('Invalid sandbox path')
    return json.dumps(value, ensure_ascii=False)


def library_commands(address):
    import ctypes

    if not address:
        raise ValueError('Missing loaded Mach-O header')
    magic, _, _, _, count, size, _ = struct.unpack('=7I', ctypes.string_at(address, 28))
    if magic not in (0xfeedface, 0xfeedfacf) or size > 1024 * 1024 or count > size // 8:
        raise ValueError('Invalid loaded Mach-O header')
    commands = ctypes.string_at(address + (32 if magic == 0xfeedfacf else 28), size)
    names, rpaths, offset = [], [], 0
    for _ in range(count):
        if offset + 8 > size:
            raise ValueError('Truncated Mach-O load command')
        kind, length = struct.unpack_from('=2I', commands, offset)
        if length < 8 or offset + length > size:
            raise ValueError('Invalid Mach-O load command')
        if kind in (0xc, 0xd, 0x80000018, 0x8000001f, 0x20, 0x80000023, 0x8000001c):
            minimum = 12 if kind == 0x8000001c else 24
            if length < minimum:
                raise ValueError('Truncated Mach-O library command')
            start, = struct.unpack_from('=I', commands, offset + 8)
            end = commands.find(b'\0', offset + start, offset + length)
            if start < minimum or start >= length or end < 0:
                raise ValueError('Invalid Mach-O library name')
            value = os.fsdecode(commands[offset + start:end])
            (rpaths if kind == 0x8000001c else names).append(value)
        offset += length
    return names, rpaths


def path_hops(value):
    path = Path(value).absolute()
    paths, pending, current, hops = {str(path)}, list(path.parts[1:]), Path(path.anchor), 0
    while pending:
        part = pending.pop(0)
        if part == '..':
            current = current.parent
            continue
        candidate = current / part
        if not candidate.is_symlink():
            current = candidate
            continue
        hops += 1
        if hops > 40:
            raise ValueError('Too many runtime symlink hops')
        paths.add(str(candidate))
        target = candidate.readlink()
        if target.is_absolute():
            current = Path(target.anchor)
            pending = list(target.parts[1:]) + pending
        else:
            pending = list(target.parts) + pending
        paths.add(str(current.joinpath(*pending)))
    paths.add(str(current))
    return paths


def library_paths(images, commands):
    real = {path.resolve() for path in images}
    candidates = set(images)

    def expand(name, image):
        for token, directory in (('@loader_path/', image.parent), ('@executable_path/', images[0].parent)):
            if name.startswith(token):
                return directory / name[len(token):]
        return Path(name) if Path(name).is_absolute() else None

    rpaths = {expanded for image, (_, entries) in zip(images, commands)
              for name in entries if (expanded := expand(name, image)) is not None}
    for image, (names, _) in zip(images, commands):
        for name in names:
            expanded = [directory / name[7:] for directory in rpaths] if name.startswith('@rpath/') else [expand(name, image)]
            candidates.update(path for path in expanded if path is not None)
    for image in real:
        for root in (Path('/opt/homebrew').absolute(), Path('/usr/local').absolute()):
            try:
                formula, _version, *relative = image.relative_to(root / 'Cellar').parts
            except ValueError:
                continue
            candidates.update((root / 'opt' / formula / Path(*relative), root / 'lib' / image.name))
    paths = set()
    for candidate in candidates:
        if candidate.resolve() in real:
            paths.update(path_hops(candidate))
    return paths


def ancestor_directories(files=(), directories=()):
    result = set()
    for values, is_directory in ((files, False), (directories, True)):
        for value in values:
            if not value:
                continue
            path = Path(value).absolute()
            for candidate in (path, path.resolve()):
                directory = candidate if is_directory else candidate.parent
                result.update(str(parent) for parent in (directory, *directory.parents))
    return result


def runtime():
    import ctypes
    import ssl
    import sysconfig

    dyld = ctypes.CDLL(None)
    dyld._dyld_image_count.argtypes = []
    dyld._dyld_image_count.restype = ctypes.c_uint32
    dyld._dyld_get_image_name.argtypes = [ctypes.c_uint32]
    dyld._dyld_get_image_name.restype = ctypes.c_char_p
    dyld._dyld_get_image_header.argtypes = [ctypes.c_uint32]
    dyld._dyld_get_image_header.restype = ctypes.c_void_p
    count = dyld._dyld_image_count()
    images = [Path(os.fsdecode(dyld._dyld_get_image_name(index))) for index in range(count)]
    commands = [library_commands(dyld._dyld_get_image_header(index)) for index in range(count)]
    executable = Path(sys.executable).absolute()
    prefixes = {Path(value).resolve() for value in (sys.base_prefix, sys.base_exec_prefix, sys.prefix, sys.exec_prefix)}
    for directory in (executable.parent, executable.parent.parent):
        if (directory / 'pyvenv.cfg').is_file():
            prefixes.add(directory.resolve())
    broad = {Path(value).resolve() for value in ('/', '/Users', '/tmp', '/private/tmp', '/usr', '/usr/local', '/opt', '/opt/homebrew', '/Library', '/private', '/var')}
    if not images or not images[0].is_file() or prefixes & (broad | {Path.home().resolve()}):
        raise ValueError('Runtime reference is too broad or missing')
    stdlib = sysconfig.get_path('stdlib')
    ancestors = ancestor_directories((images[0], executable),
        (stdlib, Path.cwd(), Path.home(), os.environ.get('TMPDIR', '')))
    return dict(executable=str(images[0].resolve()), launcher=str(executable), base_prefix=sys.base_prefix, stdlib=stdlib,
                ancestors=ancestors, prefixes={str(path) for path in prefixes}, libraries=library_paths(images, commands))


def profile(reads, writes, runtime=None, network=True):
    rules = ['(version 1)', '(deny default)',
             '(allow process-fork)',
             '(allow signal (target same-sandbox))',
             '(allow process-info* (target same-sandbox))',
             '(allow process-info-pidinfo process-info-setcontrol (target self))',
             '(allow sysctl-read)', '(allow file-read-metadata)']
    if network:
        rules += ['(allow network*)',
             '(allow system-socket (require-all (socket-domain AF_SYSTEM) (socket-protocol 2)))']
    rules += [
             '(allow mach-lookup (global-name "com.apple.system.opendirectoryd.libinfo") '
             '(global-name "com.apple.SystemConfiguration.configd") '
             '(global-name "com.apple.SystemConfiguration.DNSConfiguration") '
             '(global-name "com.apple.networkd") '
             '(global-name "com.apple.bsd.dirhelper") '
             '(global-name "com.apple.system.opendirectoryd.membership") '
             '(global-name "com.apple.logd") '
             '(global-name "com.apple.system.logger") '
             '(global-name "com.apple.system.notification_center") '
             '(global-name "com.apple.cfprefsd.daemon") '
             '(global-name "com.apple.cfprefsd.agent") '
             '(global-name "com.apple.diagnosticd") '
             '(global-name "com.apple.SecurityServer") '
             '(global-name "com.apple.ocspd") '
             '(global-name "com.apple.trustd.agent"))',
             '(allow ipc-posix-shm-read* (ipc-posix-name "apple.shm.notification_center") '
             '(ipc-posix-name-regex #"^apple[.]cfprefs[.]"))',
             '(allow file-read* file-write-data '
             '(require-all (require-any (literal "/dev/null") (literal "/dev/zero")) (vnode-type CHARACTER-DEVICE)))',
             '(allow file-read* file-write-data file-ioctl '
             '(require-all (literal "/dev/dtracehelper") (vnode-type CHARACTER-DEVICE)))',
             '(allow file-read-data (literal "/Library/Preferences/.GlobalPreferences.plist") '
             '(literal "/Library/Managed Preferences/.GlobalPreferences.plist"))']
    rules.append('(allow file-read* (literal ' + quoted(Path.home() / '.CFUserTextEncoding') + '))')
    for path in ('/Library/Preferences/Logging', '/System/Library/Preferences/Logging'):
        rules.append('(allow file-read* (subpath ' + quoted(path) + '))')
    for path in sorted(reads | writes):
        rules.append('(allow file-read* (subpath ' + quoted(path) + '))')
    for path in sorted(writes):
        rules.append('(allow file-write* (subpath ' + quoted(path) + '))')
    if runtime is not None:
        ancestors = set(runtime.get('ancestors', ())) | ancestor_directories(
            (runtime['executable'], runtime['launcher']),
            (runtime.get('stdlib', runtime['base_prefix']), Path.cwd(), Path.home(), os.environ.get('TMPDIR', '')))
        for path in sorted(ancestors):
            rules.append('(allow file-read-metadata file-read-data (literal ' + quoted(path) + '))')
        rules.append('(allow process-exec (literal ' + quoted(runtime['executable']) + '))')
        for path in sorted(runtime['prefixes']):
            rules.append('(allow file-read* file-map-executable (subpath ' + quoted(path) + '))')
        for path in sorted(runtime['libraries']):
            rules.append('(allow file-read* file-map-executable (literal ' + quoted(path) + '))')
    for path in ('/System/Library', '/usr/lib', '/System/Cryptexes/App', '/System/Cryptexes/OS',
                 '/System/Volumes/Preboot/Cryptexes/App/System', '/System/Volumes/Preboot/Cryptexes/OS'):
        rules.append('(allow file-read* file-map-executable (subpath ' + quoted(path) + '))')
    return '\n'.join(rules)


SYSTEM_READS = ('/usr/share/locale', '/usr/share/icu', '/usr/share/zoneinfo', '/usr/share/zoneinfo.default',
    '/private/var/db/timezone', '/dev/null', '/dev/random', '/dev/urandom', '/private/etc/ssl', '/private/etc/localtime',
    '/private/etc/passwd', '/private/etc/resolv.conf', '/private/etc/hosts', '/private/etc/services', '/private/etc/protocols', '/var/empty')
BROAD = ('/', '/Users', '/tmp', '/private/tmp', '/private', '/var', '/private/var', '/usr', '/usr/local', '/opt', '/opt/homebrew',
    '/Library', '/System', '/Applications', '/Volumes')


def manifest_reads(manifest):
    manifest = Path(manifest).absolute()
    if manifest.is_symlink() or not manifest.is_file() or manifest.stat().st_size > 1024 * 1024:
        raise ValueError('Invalid decoder manifest')
    if manifest.stat().st_uid != os.getuid() or manifest.stat().st_mode & 0o022:
        raise ValueError('The decoder manifest must be private')
    broad = {Path(path).resolve() for path in BROAD} | {Path.home().resolve()}
    reads = {manifest}

    def walk(value):
        if isinstance(value, dict):
            for child in value.values():
                walk(child)
        elif isinstance(value, list):
            for child in value:
                walk(child)
        elif isinstance(value, str) and value.startswith('/'):
            target = Path(value)
            if target.resolve() in broad:
                raise ValueError('Decoder reference is too broad')
            if target.exists():
                reads.add(target)

    walk(json.loads(manifest.read_text()))
    return reads


def decoder_command(worker, manifest):
    worker, manifest = Path(worker).absolute(), Path(manifest).absolute()
    if not worker.is_file():
        raise ValueError('Decoder worker is missing')
    if worker.parent.resolve() in {Path(path).resolve() for path in BROAD} | {Path.home().resolve()}:
        raise ValueError('Runtime reference is too broad')
    resolved = runtime()
    reads = {worker.parent, *manifest_reads(manifest), *(Path(path) for path in SYSTEM_READS)}
    reads = {str(path) for path in reads} | {str(path.resolve()) for path in reads}
    environment = {'PATH': '/usr/bin:/bin', 'HOME': '/var/empty', 'TMPDIR': '/var/empty', 'LANG': 'en_US.UTF-8',
        'PYTHONNOUSERSITE': '1', 'HF_HUB_OFFLINE': '1', 'TRANSFORMERS_OFFLINE': '1', '__PYVENV_LAUNCHER__': resolved['launcher']}
    command = ['/usr/bin/sandbox-exec', '-p', profile(reads, set(), resolved, network=False),
               resolved['executable'], '-B', '-E', '-s', '-u', str(worker), '--manifest', str(manifest)]
    return command, environment


def _expand_paths(paths):
    return {str(path) for path in paths} | {str(path.resolve()) for path in paths}


def _voice_paths(profile_path, cache=None, output=None):
    broad = {Path(path).resolve() for path in BROAD} | {Path.home().resolve()}
    reads, writes, cache_dirs, visited = set(), set(), set(), set()

    def validate_write(value, label, *, allow_dir=True):
        if not isinstance(value, str) or not Path(value).is_absolute():
            raise ValueError(f'Invalid voice {label} path')
        target = Path(value)
        if target.is_symlink() or target.resolve() in broad:
            raise ValueError(f'Voice {label} reference is too broad or linked')
        if not allow_dir and target.is_dir():
            raise ValueError(f'Voice {label} path must be a file')
        writes.add(target)
        if allow_dir:
            cache_dirs.add(target)

    def inspect(path):
        path = Path(path)
        if not path.is_absolute():
            raise ValueError('Invalid voice profile path')
        if path.is_symlink() or not path.is_file() or path.stat().st_size > 1024 * 1024:
            raise ValueError('Invalid voice profile')
        if path.stat().st_uid != os.getuid() or path.stat().st_mode & 0o022:
            raise ValueError('The voice profile must be private')
        resolved_key = str(path.resolve())
        if resolved_key in visited or len(visited) >= 8:
            raise ValueError('Invalid recursive voice profile')
        visited.add(resolved_key)
        reads.add(path)

        def walk(value, key=''):
            if isinstance(value, dict):
                for name, child in value.items():
                    walk(child, name)
            elif isinstance(value, list):
                for child in value:
                    walk(child, key)
            elif key == 'cache_dir':
                validate_write(value, 'cache')
            elif key == 'base_profile':
                if not isinstance(value, str) or not Path(value).is_absolute():
                    raise ValueError('Invalid voice base profile path')
                inspect(value)
            elif isinstance(value, str) and value.startswith('/'):
                target = Path(value)
                if target.resolve() in broad:
                    raise ValueError('Voice reference is too broad')
                if target.exists():
                    reads.add(target)

        walk(json.loads(path.read_text()))

    inspect(profile_path)
    if cache is not None:
        validate_write(str(cache), 'cache')
    if output is not None:
        validate_write(str(output), 'output', allow_dir=False)
    if not writes:
        raise ValueError('Voice cache directory is required')
    return reads, writes, cache_dirs


def _voice_command(worker, profile_path, cache=None, output=None):
    worker, profile_path = Path(worker).absolute(), Path(profile_path)
    if not worker.is_file():
        raise ValueError('Voice worker is missing')
    broad = {Path(path).resolve() for path in BROAD} | {Path.home().resolve()}
    if worker.parent.resolve() in broad:
        raise ValueError('Runtime reference is too broad')
    reads, writes, cache_dirs = _voice_paths(profile_path, cache=cache, output=output)
    reads.add(worker.parent)
    bridge = worker.parent.parent
    for extra in (bridge / 'voice', bridge / 'parent_watch.py'):
        if extra.exists() and not extra.is_symlink() and extra.resolve() not in broad:
            reads.add(extra)
    reads.update(Path(path) for path in SYSTEM_READS)
    resolved = runtime()
    environment = {'PATH': '/usr/bin:/bin', 'HOME': '/var/empty', 'TMPDIR': '/var/empty', 'LANG': 'en_US.UTF-8',
        'PYTHONNOUSERSITE': '1', 'HF_HUB_OFFLINE': '1', 'TRANSFORMERS_OFFLINE': '1', '__PYVENV_LAUNCHER__': resolved['launcher']}
    command = ['/usr/bin/sandbox-exec', '-p', profile(_expand_paths(reads), _expand_paths(writes), resolved, network=False),
               resolved['executable'], '-B', '-E', '-s', '-u', str(worker), '--profile', str(profile_path)]
    return command, environment, cache_dirs


def voice_command(worker, profile_path, cache=None, output=None):
    command, environment, _ = _voice_command(worker, profile_path, cache=cache, output=output)
    return command, environment


def launch(args):
    if args.kind == 'voice':
        python = Path(args.python).absolute()
        if not python.is_file():
            raise ValueError('Retained worker setup is missing')
        command, environment, cache_dirs = _voice_command(args.worker, args.resource, cache=args.cache)
        for directory in sorted(cache_dirs):
            directory.mkdir(parents=True, exist_ok=True, mode=0o700)
            if directory.is_symlink() or not directory.is_dir():
                raise ValueError('The voice cache directory must be a directory')
            if directory.stat().st_uid != os.getuid() or directory.stat().st_mode & 0o077:
                raise ValueError('The voice cache directory must be private')
        os.chdir('/var/empty')
        os.execve('/usr/bin/sandbox-exec', ['sandbox-exec', *command[1:]], environment)
        return
    if args.kind not in ('plan', 'account') or args.cache is not None:
        raise ValueError('This retained worker has no qualified Mac sandbox')
    python, worker, resource = (Path(value).absolute() for value in (args.python, args.worker, args.resource))
    if not python.is_file() or not worker.is_file() or resource.is_symlink() or not resource.is_dir():
        raise ValueError('Retained worker setup is missing')
    if resource.stat().st_uid != os.getuid() or resource.stat().st_mode & 0o077:
        raise ValueError('The account directory must be private')
    if args.kind == 'account' and not (resource / 'native-owner-v1').is_file():
        raise ValueError('Only an initialized native account can be written')
    resolved = runtime()
    reads = {worker.parent}
    if worker.parent.resolve() in {Path(path).resolve() for path in ('/', '/Users', '/tmp', '/private/tmp')} | {Path.home().resolve()}:
        raise ValueError('Runtime reference is too broad')
    reads |= {Path(path) for path in ('/usr/share/locale', '/usr/share/icu', '/usr/share/zoneinfo', '/usr/share/zoneinfo.default',
        '/private/var/db/timezone', '/dev/null', '/dev/random', '/dev/urandom', '/private/etc/ssl', '/private/etc/localtime',
        '/private/etc/passwd', '/private/etc/resolv.conf', '/private/etc/hosts', '/private/etc/services', '/private/etc/protocols', '/var/empty')}
    reads.add(resource)
    reads = {str(path) for path in reads} | {str(path.resolve()) for path in reads}
    writes = {str(resource.resolve())} if args.kind == 'account' else set()
    environment = {'PATH': '/usr/bin:/bin', 'HOME': '/var/empty', 'TMPDIR': '/var/empty',
        'LANG': 'en_US.UTF-8', '__PYVENV_LAUNCHER__': resolved['launcher']}
    os.chdir('/var/empty')
    os.execve('/usr/bin/sandbox-exec', ['sandbox-exec', '-p', profile(reads, writes, resolved),
              resolved['executable'], '-B', '-E', '-s', '-u', str(worker)], environment)
