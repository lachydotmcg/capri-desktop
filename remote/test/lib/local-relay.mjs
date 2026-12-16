import { createHash } from 'node:crypto';
import { createServer } from 'node:http';

const MAGIC = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const ROUTE = /^\/v1\/rooms\/([^/]+)\/(pc|phone)$/;

const encodeFrame = (opcode, data) => {
  const payload = Buffer.isBuffer(data) ? data : Buffer.from(data);
  const len = payload.length;
  let header;
  if (len < 126) {
    header = Buffer.from([0x80 | opcode, len]);
  } else if (len < 65536) {
    header = Buffer.alloc(4);
    header[0] = 0x80 | opcode;
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.alloc(10);
    header[0] = 0x80 | opcode;
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }
  return Buffer.concat([header, payload]);
};

const attachWs = (socket, onMessage, onClose) => {
  let buf = Buffer.alloc(0);
  let closed = false;
  const finish = () => {
    if (closed) return;
    closed = true;
    onClose();
  };
  const sendText = msg => {
    if (!closed && !socket.destroyed) socket.write(encodeFrame(0x1, Buffer.from(typeof msg === 'string' ? msg : JSON.stringify(msg), 'utf8')));
  };
  const sendBinary = bytes => {
    if (!closed && !socket.destroyed) socket.write(encodeFrame(0x2, Buffer.from(bytes)));
  };
  const close = (code = 1000, reason = '') => {
    if (closed) return;
    closed = true;
    try {
      const r = Buffer.from(reason, 'utf8');
      const p = Buffer.alloc(2 + r.length);
      p.writeUInt16BE(code, 0);
      r.copy(p, 2);
      socket.write(encodeFrame(0x8, p));
    } catch {}
    socket.end();
    onClose();
  };

  socket.on('data', chunk => {
    buf = Buffer.concat([buf, chunk]);
    for (;;) {
      if (buf.length < 2) return;
      const b0 = buf[0];
      const b1 = buf[1];
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      let len = b1 & 0x7f;
      let offset = 2;
      if (len === 126) {
        if (buf.length < 4) return;
        len = buf.readUInt16BE(2);
        offset = 4;
      } else if (len === 127) {
        if (buf.length < 10) return;
        len = Number(buf.readBigUInt64BE(2));
        offset = 10;
      }
      const need = offset + (masked ? 4 : 0) + len;
      if (buf.length < need) return;
      let payload = Buffer.from(buf.subarray(offset + (masked ? 4 : 0), need));
      if (masked) {
        const mask = buf.subarray(offset, offset + 4);
        for (let i = 0; i < payload.length; i++) payload[i] ^= mask[i & 3];
      }
      buf = buf.subarray(need);
      if (opcode === 0x8) {
        finish();
        socket.end();
        return;
      }
      if (opcode === 0x9) {
        if (!closed && !socket.destroyed) socket.write(encodeFrame(0xA, payload));
        continue;
      }
      if (opcode === 0xA) continue;
      if (opcode === 0x1) onMessage(true, payload.toString('utf8'));
      else if (opcode === 0x2) onMessage(false, new Uint8Array(payload));
    }
  });
  socket.on('close', finish);
  socket.on('error', finish);
  return { sendText, sendBinary, close };
};

export async function startLocalRelay() {
  const rooms = new Map();
  const getRoom = id => {
    let room = rooms.get(id);
    if (!room) {
      room = { pc: null, phones: new Map(), pending: new Map(), seq: 0 };
      rooms.set(id, room);
    }
    return room;
  };
  const sockets = new Set();
  const server = createServer((req, res) => {
    res.writeHead(200, { 'content-type': 'text/plain; charset=utf-8' });
    res.end('Capri Remote relay, protocol 1\n');
  });

  server.on('upgrade', (req, socket) => {
    const url = new URL(req.url, 'http://127.0.0.1');
    const match = ROUTE.exec(url.pathname);
    const key = req.headers['sec-websocket-key'];
    if (!match || !key) {
      socket.destroy();
      return;
    }
    const accept = createHash('sha1').update(key + MAGIC).digest('base64');
    socket.write(
      'HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' +
      accept + '\r\n\r\n'
    );
    sockets.add(socket);
    const room = getRoom(match[1]);
    const role = match[2];
    let peerDevice = null;
    let pendingId = null;

    const client = attachWs(socket, (isText, data) => {
      if (!isText) {
        if (role === 'pc') {
          if (data.length < 17) return;
          const devId = Buffer.from(data.subarray(0, 16)).toString('base64url');
          const phone = room.phones.get(devId);
          if (phone) phone.sendBinary(data.subarray(16));
        } else if (peerDevice && room.pc) {
          const idBytes = Buffer.from(peerDevice, 'base64url');
          room.pc.sendBinary(Buffer.concat([idBytes, Buffer.from(data)]));
        }
        return;
      }
      let frame;
      try { frame = JSON.parse(data); } catch { return; }
      if (frame.t === 'ping') { client.sendText({ t: 'pong' }); return; }
      if (role === 'pc') {
        if (frame.t === 'auth') {
          if (room.pc && room.pc !== client) {
            const oldPc = room.pc;
            room.pc = null;
            oldPc.sendText({ t: 'error', code: 'replaced', message: 'Capri connected to this room again from somewhere else.' });
            oldPc.close(4409, 'replaced');
          }
          room.pc = client;
          client.sendText({ t: 'ready', devices: room.phones.size });
          for (const phone of room.phones.values()) phone.sendText({ t: 'presence', pc: true });
        } else if (frame.t === 'code') {
          client.sendText({ t: 'ok', op: 'code' });
        } else if (frame.t === 'admit') {
          const waiting = room.pending.get(frame.pending);
          room.pending.delete(frame.pending);
          if (waiting) {
            waiting.sendText({ t: 'pair-reply', env: frame.env });
            waiting.close(4001, 'admitted');
          }
          client.sendText({ t: 'ok', op: 'admit' });
        }
        return;
      }
      if (frame.t === 'pair') {
        pendingId = 'p' + (++room.seq);
        room.pending.set(pendingId, client);
        client.sendText({ t: 'waiting' });
        if (room.pc) room.pc.sendText({ t: 'pending', id: pendingId, nonce: frame.nonce, env: frame.env });
      } else if (frame.t === 'auth') {
        peerDevice = frame.device;
        const oldPhone = room.phones.get(peerDevice);
        if (oldPhone && oldPhone !== client) {
          room.phones.delete(peerDevice);
          if (room.pc) room.pc.sendText({ t: 'left', device: peerDevice });
          oldPhone.sendText({ t: 'error', code: 'replaced', message: 'This phone connected again from another tab or window.' });
          oldPhone.close(4409, 'replaced');
        }
        room.phones.set(peerDevice, client);
        client.sendText({ t: 'ready', pc: !!room.pc });
        if (room.pc) room.pc.sendText({ t: 'joined', device: peerDevice });
      }
    }, () => {
      sockets.delete(socket);
      if (role === 'pc' && room.pc === client) {
        room.pc = null;
        for (const phone of room.phones.values()) phone.sendText({ t: 'presence', pc: false });
      } else {
        if (pendingId && room.pending.get(pendingId) === client) room.pending.delete(pendingId);
        if (peerDevice && room.phones.get(peerDevice) === client) {
          room.phones.delete(peerDevice);
          if (room.pc) room.pc.sendText({ t: 'left', device: peerDevice });
        }
      }
    });
  });

  await new Promise((resolve, reject) => {
    server.on('error', reject);
    server.listen(0, '127.0.0.1', resolve);
  });
  const port = server.address().port;
  return {
    base: `http://127.0.0.1:${port}`,
    ws: `ws://127.0.0.1:${port}`,
    port,
    stop: () => new Promise(resolve => {
      for (const s of sockets) s.destroy();
      server.close(() => resolve());
    })
  };
}
