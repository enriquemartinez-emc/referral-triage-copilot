// Stands in for the hosted model in the end-to-end test. Its answers are fixed test data, not real model output.
import { createServer } from 'node:http';

const toolCall = (id, name, args) => ({
  id,
  type: 'function',
  function: { name, arguments: JSON.stringify(args) },
});

const lookups = {
  role: 'assistant',
  content: null,
  tool_calls: [
    toolCall('call_1', 'get_patient_summary', {}),
    toolCall('call_2', 'search_guidelines', { query: 'chest pain at rest' }),
  ],
};

const proposal = {
  outcome: 'Triage',
  urgency: 'Emergency',
  specialty: 'Cardiology',
  rationale: 'Scripted answer for the end-to-end test.',
  missingInformation: [],
  citations: [
    { sourceId: 'patient_summary', quote: 'Year of birth:' },
    { sourceId: 'letter', quote: 'the longest episode lasted 25 minutes' },
  ],
};

function answer({ tools, messages }) {
  if (!tools) return { role: 'assistant', content: JSON.stringify(proposal) };
  return messages.some((message) => message.role === 'tool')
    ? { role: 'assistant', content: 'Done' }
    : lookups;
}

createServer(async (request, response) => {
  let body = '';
  for await (const chunk of request) body += chunk;
  const message = answer(JSON.parse(body));
  response.setHeader('Content-Type', 'application/json');
  response.end(
    JSON.stringify({
      id: 'fake',
      object: 'chat.completion',
      created: 0,
      model: 'fake-model',
      choices: [{ index: 0, message, finish_reason: message.tool_calls ? 'tool_calls' : 'stop' }],
      usage: { prompt_tokens: 0, completion_tokens: 0, total_tokens: 0 },
    }),
  );
}).listen(8081);
