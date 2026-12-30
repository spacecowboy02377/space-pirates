// Test fixture only: two authenticated TLS legs. No plaintext network socket carries game data.
// This is NOT part of the candidate. Both .NET ends use SslStream as clients of this fixture.
import net from 'node:net';
import tls from 'node:tls';
import readline from 'node:readline';

const loopback = '127.0.0.1';
const input = readline.createInterface({input:process.stdin, crlfDelay:Infinity});
const active = new Set();
let server, pairs = 0, forwards = 0, backwards = 0;
const protocols = new Set();
const watchdog = setTimeout(() => process.exit(3), 45000);
process.on('uncaughtException', () => { process.stderr.write('TLS fixture error\n'); process.exit(2); });
input.once('line', line => {
  const {port, require12, key, cert} = JSON.parse(line);
  if (!Number.isInteger(port) || port < 1024 || port > 65535) throw Error();
  const options = {key, cert, minVersion:'TLSv1.2', maxVersion:require12 ? 'TLSv1.2' : 'TLSv1.3', handshakeTimeout:5000};
  const secureContext = tls.createSecureContext(options);
  server = tls.createServer(options, guest => {
    guest.pause();
    const socket = net.createConnection({host:loopback, port});
    let host;
    function done() {
      guest.destroy(); host?.destroy(); socket.destroy();
      active.delete(socket); active.delete(guest);
    }
    active.add(socket);
    guest.once('error',done).once('close',done);
    socket.once('error',done).once('close',done);
    socket.setTimeout(7000,done);
    socket.once('connect',() => {
      if (guest.destroyed) return done();
      host = new tls.TLSSocket(socket, {isServer:true,secureContext});
      host.once('error',done).once('close',done);
      host.once('secure',() => {
        socket.setTimeout(0);
        protocols.add(guest.getProtocol()); protocols.add(host.getProtocol()); ++pairs;
        guest.on('data',b => forwards += b.length);
        host.on('data',b => backwards += b.length);
        guest.pipe(host).pipe(guest);
      });
    });
  });
  server.maxConnections = 32;
  server.on('connection', socket => {
    active.add(socket);
    socket.once('close',()=>active.delete(socket));
  });
  server.listen({host:loopback,port:0,exclusive:true},()=>process.stdout.write(server.address().port+'\n'));
});
input.on('close',() => {
  for (const s of active) s.destroy();
  if (!server) process.exit(1);
  server.close(() => {
    clearTimeout(watchdog);
    process.stdout.write(JSON.stringify({pairs,forwards,backwards,protocols:[...protocols],closed:true})+'\n');
  });
});
