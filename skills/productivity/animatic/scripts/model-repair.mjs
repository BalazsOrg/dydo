import fs from "node:fs";
import path from "node:path";
import os from "node:os";
import { createHash, randomUUID } from "node:crypto";

const entry = file => fs.lstatSync(file, { throwIfNoEntry: false });
const archivePrefix = ".kokoro-recovered-";

// A PID has meaning only on the originating host and in its PID namespace.
// A live or reused PID, inaccessible process, or unrecognized record blocks repair.
function ownerScope(root) {
  const namespace = process.platform === "linux" ? fs.readlinkSync("/proc/self/ns/pid") : "";
  return createHash("sha256").update(JSON.stringify([root, os.hostname(), process.platform, namespace])).digest("hex");
}

function ownerName(root) {
  return `owner-${ownerScope(root)}-${process.pid}-${randomUUID()}`;
}

function interruptedOwner(lock, root) {
  const uncertain = Error(`Kokoro repair ownership uncertain. Inspect ${lock} and confirm the original writer has stopped before manual recovery`);
  if (!entry(lock).isDirectory()) throw uncertain;
  const owners = fs.readdirSync(lock).filter(name => name.startsWith("owner-"));
  const [owner] = owners;
  if (owners.length !== 1 || !entry(path.join(lock, owner)).isDirectory()) throw uncertain;
  const match = /^owner-([a-f0-9]{64})-([1-9]\d*)-([a-f0-9-]{36})$/.exec(owner);
  if (!match || match[1] !== ownerScope(root)) throw uncertain;
  try {
    process.kill(Number(match[2]), 0);
  } catch (error) {
    if (error.code === "ESRCH") return owner;
    throw uncertain;
  }
  throw Error(`Kokoro repair in progress (PID ${match[2]}). Wait for it to finish and run check again`);
}

function checkDirectory(dir) {
  const stat = entry(dir);
  if (stat && !stat.isDirectory()) throw Error(`expected a model directory at ${dir}`);
  return !!stat;
}

function checkDestination(destination, files) {
  for (const dir of [path.dirname(destination), destination, path.join(destination, "onnx")]) checkDirectory(dir);
  for (const name of files) {
    const file = path.join(destination, name);
    const stat = entry(file);
    if (stat && !stat.isFile()) throw Error(`expected a model file at ${file}`);
  }
}

// The previous bundle and the unique owner record travel with the lock.
// Only a claimant that renames the exact dead owner's record may recover it.
function recover({ root, lock, destination, approve }) {
  const owner = interruptedOwner(lock, root);
  const previous = path.join(lock, "previous");
  const parent = path.dirname(destination);
  checkDirectory(parent);
  const live = checkDirectory(destination);
  const restore = checkDirectory(previous) && !live;
  const retained = path.join(root, archivePrefix + owner.slice(-36));
  if (entry(retained)) throw Error(`Recovery destination occupied. Inspect ${retained}`);
  const action = restore ? "Recreate the parent if missing and restore the previous bundle" : "Preserve the current state";
  approve("recover", `Interrupted Kokoro repair at ${lock}`,
    `${action} at ${destination} and retain recovery files at ${retained} without downloading`, [owner, live]);
  fs.renameSync(path.join(lock, owner), path.join(lock, ownerName(root)));
  if (restore) {
    if (!checkDirectory(parent)) fs.mkdirSync(parent);
    if (!entry(destination)) fs.renameSync(previous, destination);
  }
  fs.renameSync(lock, retained);
  return `Local recovery (retained files at ${retained})`;
}

function generation(root) {
  return entry(root) ? fs.readdirSync(root).filter(name => name.startsWith(archivePrefix)).sort().join(",") : "";
}

async function promote({ root, destination, verify }, incoming, previous) {
  const replacing = fs.existsSync(destination);
  if (replacing) fs.renameSync(destination, previous);
  let published = false;
  try {
    fs.renameSync(incoming, destination);
    published = true;
    return await verify(root);
  } catch (error) {
    if (published) fs.renameSync(destination, incoming);
    if (replacing) fs.renameSync(previous, destination);
    throw error;
  }
}

async function stageModel(options, previous) {
  const { lock, id, files, destination, download, verify } = options;
  await download(lock);
  const incoming = path.join(lock, id);
  checkDestination(destination, files);
  if (fs.existsSync(destination)) {
    const managed = new Set(files.map(name => path.join(destination, name)));
    fs.cpSync(destination, incoming, {
      recursive: true, verbatimSymlinks: true, filter: source => !managed.has(source),
    });
  }
  await verify(lock);
  return promote(options, incoming, previous);
}

async function replaceModel(options, approvedGeneration) {
  const { root, lock, destination, files } = options;
  checkDestination(destination, files);
  fs.mkdirSync(path.dirname(destination), { recursive: true });
  const staging = fs.mkdtempSync(path.join(root, ".kokoro-"));
  const previous = path.join(lock, "previous");
  let verified = false;
  try {
    fs.mkdirSync(path.join(staging, ownerName(root)));
    // A nonempty directory cannot replace another nonempty directory by rename.
    if (entry(lock)) throw Error("Kokoro repair already in progress. Run check again");
    fs.renameSync(staging, lock);
    try {
      if (generation(root) !== approvedGeneration) throw Error("Recovery changed the model state. Run check again");
      const model = await stageModel(options, previous);
      verified = true;
      return model;
    } finally {
      if (verified || !entry(previous)) fs.renameSync(lock, staging);
      else console.error(`Previous model retained at ${previous}. Run check for local recovery`);
    }
  } finally {
    fs.rmSync(staging, { recursive: true, force: true });
  }
}

export async function prepareModel(options) {
  const { root, id, files, voice, load, checkVoice, approve } = options;
  const lock = path.join(root, ".kokoro-repair.lock");
  const destination = path.join(root, id);
  // A standalone voice failure must not prompt for a model download.
  // During replacement it must still trigger rollback before the lock is released.
  const checked = model => {
    checkVoice();
    return model;
  };
  const context = { ...options, lock, destination, verify: async dir => checked(await load(dir)) };
  if (entry(lock)) return { step: recover(context) };
  let model;
  try {
    model = await load(root);
  } catch (error) {
    checkDestination(destination, files);
    const version = generation(root);
    approve("model", `Kokoro model for ${voice} unavailable: ${error.message}`,
      `Download and replace the q8 weights, tokenizer and configuration in ${destination} (about 90 MB)`, [version]);
    return { model: await replaceModel(context, version), step: "Kokoro" };
  }
  return { model: checked(model) };
}
