/**
 * Types for the assistant's API responses. POST /api/assistant answers in
 * camelCase, so these shapes are the payload one to one. The `session` blob
 * is an opaque value the browser carries between turns.
 */

export type ToolTrace = {
  tool: string;
  arguments: string;
};

export type Usage = {
  inputTokens: number;
  outputTokens: number;
  reasoningTokens: number;
  cachedInputTokens: number;
  cost: number;
  currency: string;
  inputPricePerMillion: number;
  outputPricePerMillion: number;
};

export type AskResult = {
  reply: string;
  session: unknown;
  tools: ToolTrace[];
  usage: Usage | null;
};
