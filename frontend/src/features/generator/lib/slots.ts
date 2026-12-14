import { RoleRule } from './types';

export function linesToSlots(text: string) {
  return text
    .split('\n')
    .map(line => line.trim())
    .filter(Boolean);
}

/*
 * A role rule is "incomplete" when it has slots but no role: a blank role never matches
 * at runtime, so those slots would be dropped silently. Such a rule blocks generation
 * until it is given a role or removed, so no granted capability is lost quietly.
 * Limit/window/timeout alone do not count — a new rule is seeded with the base values,
 * and those are harmless to drop because they equal the base.
 */
export function ruleIsIncomplete(rule: RoleRule) {
  return !rule.role.trim() && !!rule.slots.trim();
}

/*
 * Appends slot lines to an editor's text, skipping any already present, so a wizard
 * never duplicates a line and never disturbs what is already there.
 */
export function mergeSlots(existing: string, additions: string[]) {
  const have = new Set(
    existing
      .split('\n')
      .map(line => line.trim())
      .filter(Boolean),
  );
  const fresh = additions.filter(line => !have.has(line));
  if (fresh.length === 0) {
    return existing;
  }
  const trimmed = existing.trimEnd();
  return (trimmed ? trimmed + '\n' : '') + fresh.join('\n') + '\n';
}

/*
 * Folder-kind slots take a FOLDER as their argument (Utilities.MatchesFolder) — pinning one
 * to a folder restricts it to that exact folder, not its subfolders. Every other slot below
 * takes a FILENAME (Utilities.MatchesFile) instead, so pinning it to the same bare folder
 * path would be unsatisfiable: no real filename ever equals the empty trailing segment a
 * folder path leaves, and the pin would silently deny every call rather than fail loudly.
 * [io.path.get-folder] is left out of FILE_SLOTS entirely — it is a pure string utility with
 * no filesystem side effect and a third, unrelated matching rule if ever pinned, so it is
 * granted unconditionally alongside the read slots instead of forced into either shape.
 */
export const FOLDER_KIND_SLOTS = new Set([
  'io.file.list',
  'io.file.list-recursively',
  'io.file.search',
  'io.folder.exists',
  'io.folder.list',
  'io.folder.list-recursively',
]);

// Only slots that read. A sandbox can never be granted a slot that changes the file system.
export const FILE_SLOTS = {
  read: [
    'io.file.load',
    'io.file.load.binary',
    'io.file.exists',
    'io.file.list',
    'io.file.list-recursively',
    'io.file.search',
    'io.folder.exists',
    'io.folder.list',
    'io.folder.list-recursively',
  ],
};

/*
 * Slots that change the file system, which the backend refuses inside any [whitelist]
 * ("can never be used inside a [whitelist]"), pinned or not. A sandbox that has to save a
 * file runs a file that does, granted by name through [execute-file] or [io.file.execute].
 */
export const FILE_CHANGING_SLOTS = new Set([
  'io.file.copy',
  'io.file.delete',
  'io.file.move',
  'io.file.patch',
  'io.file.save',
  'io.file.save.binary',
  'io.file.unzip',
  'io.folder.copy',
  'io.folder.create',
  'io.folder.delete',
  'io.folder.move',
  'io.stream.save-file',
]);

// The slot lines, pinned or not, that name a slot a sandbox can never be granted.
export function refusedSlots(lines: string): string[] {
  return linesToSlots(lines)
    .map(raw => raw.split(':')[0])
    .filter(name => FILE_CHANGING_SLOTS.has(name));
}

/*
 * Builds one slot's vocabulary line for a given folder — folder-kind slots pin the folder
 * verbatim; file-kind slots append a wildcard filename (optionally narrowed to an extension),
 * since that is the only way Utilities.Matches ever admits a real file inside a folder.
 */
export function fileSystemPin(slot: string, folder: string, extension: string): string {
  if (!folder) {
    return slot;
  }
  const normalized = folder.endsWith('/') ? folder : folder + '/';
  if (FOLDER_KIND_SLOTS.has(slot)) {
    return slot + ':' + normalized;
  }
  const ext = extension.trim().replace(/^\.+/, '');
  return slot + ':' + normalized + '*' + (ext ? '.' + ext : '');
}

/*
 * Slots whose pinned argument IS their security boundary — granting one with no pin
 * widens it from "this one file/folder/database/slot" to "anything on the server":
 * [execute]/[signal]/[try-signal]/[execute-file]/[io.file.execute] run arbitrary code or
 * files with full trust; [data.connect] reaches any configured database, including the
 * system one; every [http.*] slot reaches any URL, including the server's own network, and the
 * backend refuses it unpinned; every file and folder slot reaches any path on the filesystem. A
 * bare line (no ":value"), one ending right after the colon, or a pin of nothing but wildcards
 * is unpinned.
 */
export const UNPINNED_RISK_SLOTS = new Set([
  'execute',
  'signal',
  'try-signal',
  'execute-file',
  'io.file.execute',
  'data.connect',
  'http.get',
  'http.post',
  'http.put',
  'http.patch',
  'http.delete',
  ...FOLDER_KIND_SLOTS,
  ...FILE_SLOTS.read,
]);

/*
 * The file and folder slots the backend refuses to let a [whitelist] grant without a pin, since
 * the path they read or execute IS their security boundary. The generator blocks an endpoint whose
 * base or role vocabularies name one unpinned, so a rule that could never run is not generated by
 * accident. [io.path.get-folder] is a pure string utility, so it stays out.
 */
export const PIN_REQUIRED_FILE_SLOTS = new Set([
  'execute-file',
  'io.file.execute',
  'io.file.mixin',
  'load-file',
  'io.file.load-recursively',
  'io.stream.open-file',
  ...FILE_SLOTS.read,
]);

/*
 * The outbound HTTP verbs are pin-required on the backend as well: a [whitelist] refuses to
 * grant one without a URL pin, and the pin is their whole security boundary.
 */
export const HTTP_SLOTS = new Set([
  'http.get',
  'http.post',
  'http.put',
  'http.patch',
  'http.delete',
]);

/*
 * Builds a URL pin from what the wizard's user typed: an address without a scheme becomes
 * https, and one without wildcards gets a trailing '/*' so the pin matches anything at or
 * below it. Scheme, host and port stay exact either way.
 */
export function httpPin(url: string): string {
  const trimmed = url.trim();
  const withScheme = trimmed.includes('://') ? trimmed : 'https://' + trimmed;
  let withoutTrailingSlash = withScheme;
  while (withoutTrailingSlash.endsWith('/')) {
    withoutTrailingSlash = withoutTrailingSlash.slice(0, -1);
  }
  return withoutTrailingSlash.includes('*') ? withoutTrailingSlash : withoutTrailingSlash + '/*';
}

/*
 * Returns the pin-required slots a vocabulary grants without a pin, which the backend
 * refuses when the generated endpoint evaluates its [whitelist]: file and folder reading
 * slots need a path, the http verbs a URL.
 */
export function unpinnedPinRequired(lines: string): string[] {
  const names: string[] = [];
  for (const raw of linesToSlots(lines)) {
    const colon = raw.indexOf(':');
    const name = colon === -1 ? raw : raw.slice(0, colon);
    const pin =
      colon === -1
        ? ''
        : raw
            .slice(colon + 1)
            .replaceAll('*', '')
            .trim();
    if ((PIN_REQUIRED_FILE_SLOTS.has(name) || HTTP_SLOTS.has(name)) && !pin) {
      names.push(name);
    }
  }
  return names;
}

/*
 * Scans a rule's slot lines for a slot a sandbox can never be granted, or an unpinned risk
 * slot, returning one warning per line found — surfaced inline so neither is generated by
 * accident.
 */
export function lintSlotLines(lines: string): string[] {
  const warnings: string[] = [];
  for (const raw of linesToSlots(lines)) {
    const colon = raw.indexOf(':');
    const name = colon === -1 ? raw : raw.slice(0, colon);
    const pin =
      colon === -1
        ? ''
        : raw
            .slice(colon + 1)
            .replaceAll('*', '')
            .trim();
    if (FILE_CHANGING_SLOTS.has(name)) {
      warnings.push(
        '"' +
          name +
          '" changes the file system, which a sandbox can never be granted. Put that in a ' +
          'file and grant "execute-file:" that file by name instead.',
      );
    } else if (UNPINNED_RISK_SLOTS.has(name) && !pin) {
      warnings.push(
        '"' +
          name +
          '" has no pinned argument — it would reach ANY file, folder, database ' +
          'or slot on the server instead of just one. Pin it, e.g. "' +
          name +
          ':the-one-thing".',
      );
    }
  }
  return warnings;
}
