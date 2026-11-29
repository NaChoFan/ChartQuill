import { createInterface } from 'node:readline';

const endpoint = new URL(process.argv[2] ?? 'http://127.0.0.1:5090/mcp');
if (!['http:', 'https:'].includes(endpoint.protocol) ||
    !['127.0.0.1', 'localhost', '[::1]'].includes(endpoint.hostname) ||
    endpoint.pathname !== '/mcp' || endpoint.username || endpoint.password || endpoint.search || endpoint.hash) {
  throw new Error('请提供本机病历服务的 /mcp 地址。');
}

const lines = createInterface({ input: process.stdin, crlfDelay: Infinity, terminal: false });
let protocolVersion;
for await (const line of lines) {
  if (!line.trim()) continue;
  let message;
  try { message = JSON.parse(line); }
  catch {
    process.stdout.write(JSON.stringify({ jsonrpc: '2.0', id: null, error: { code: -32700, message: 'Parse error' } }) + '\n');
    continue;
  }
  const headers = { 'Content-Type': 'application/json', Accept: 'application/json, text/event-stream' };
  if (protocolVersion && message?.method !== 'initialize') headers['MCP-Protocol-Version'] = protocolVersion;
  try {
    const response = await fetch(endpoint, {
      method: 'POST', headers, body: line, redirect: 'error', signal: AbortSignal.timeout(15000)
    });
    if (!response.ok) throw new Error('HTTP ' + response.status);
    if (response.status === 202) continue;
    const reply = await response.json();
    if (message?.method === 'initialize' && typeof reply.result?.protocolVersion === 'string')
      protocolVersion = reply.result.protocolVersion;
    process.stdout.write(JSON.stringify(reply) + '\n');
  } catch (error) {
    const description = '连接本机病历 MCP 失败，请确认演示服务已启动。';
    if (message && Object.hasOwn(message, 'id')) {
      process.stdout.write(JSON.stringify({ jsonrpc: '2.0', id: message.id, error: { code: -32000, message: description } }) + '\n');
    } else {
      process.stderr.write(description + ' ' + error.message + '\n');
    }
  }
}
