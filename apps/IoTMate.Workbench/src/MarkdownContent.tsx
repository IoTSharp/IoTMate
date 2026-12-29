import { type ElementType, type ReactNode } from "react";

type MarkdownContentProps = {
  content: string;
};

const safeUrl = (value: string) => {
  try {
    const url = new URL(value, window.location.origin);
    return url.protocol === "http:" || url.protocol === "https:" || url.protocol === "mailto:" ? url.href : null;
  } catch {
    return null;
  }
};

const renderInline = (value: string, keyPrefix: string): ReactNode[] => {
  const parts: ReactNode[] = [];
  const pattern = /(`[^`\n]+`|\*\*[^*\n]+\*\*|__[^_\n]+__|\*[^*\n]+\*|_[^_\n]+_|\[[^\]\n]+\]\([^\s)]+(?:\s+["'][^"']*["'])?\))/g;
  let cursor = 0;
  let match: RegExpExecArray | null;
  let index = 0;

  while ((match = pattern.exec(value)) !== null) {
    if (match.index > cursor) parts.push(value.slice(cursor, match.index));
    const token = match[0];
    if (token.startsWith("`")) {
      parts.push(<code key={`${keyPrefix}-code-${index}`}>{token.slice(1, -1)}</code>);
    } else if (token.startsWith("**") || token.startsWith("__")) {
      parts.push(<strong key={`${keyPrefix}-strong-${index}`}>{renderInline(token.slice(2, -2), `${keyPrefix}-strong-${index}`)}</strong>);
    } else if (token.startsWith("*") || token.startsWith("_")) {
      parts.push(<em key={`${keyPrefix}-em-${index}`}>{renderInline(token.slice(1, -1), `${keyPrefix}-em-${index}`)}</em>);
    } else {
      const link = /^\[([^\]]+)\]\(([^\s)]+)(?:\s+["'][^"']*["'])?\)$/.exec(token);
      const href = link ? safeUrl(link[2]) : null;
      if (link && href) {
        parts.push(<a key={`${keyPrefix}-link-${index}`} href={href} target="_blank" rel="noreferrer">{link[1]}</a>);
      } else {
        parts.push(token);
      }
    }
    cursor = match.index + token.length;
    index += 1;
  }

  if (cursor < value.length) parts.push(value.slice(cursor));
  return parts;
};

const inlineWithBreaks = (value: string, keyPrefix: string) => value.split("\n").flatMap((line, index) => index === 0 ? renderInline(line, `${keyPrefix}-${index}`) : [<br key={`${keyPrefix}-br-${index}`} />, ...renderInline(line, `${keyPrefix}-${index}`)]);

const isTableDivider = (line: string) => /^\s*\|?\s*:?-{3,}:?\s*(?:\|\s*:?-{3,}:?\s*)+\|?\s*$/.test(line);
const splitTableRow = (line: string) => {
  const trimmed = line.trim().replace(/^\|/, "").replace(/\|$/, "");
  return trimmed.split("|").map(cell => cell.trim());
};

const isBlockStart = (lines: string[], index: number) => {
  const line = lines[index];
  return /^\s*```/.test(line) || /^ {0,3}#{1,6}\s+/.test(line) || /^ {0,3}>/.test(line) || /^(?:\s*)(?:[-+*]|\d+\.)\s+/.test(line) || (line.includes("|") && isTableDivider(lines[index + 1] || ""));
};

const renderBlocks = (content: string): ReactNode[] => {
  const lines = content.replace(/\r\n?/g, "\n").split("\n");
  const blocks: ReactNode[] = [];
  let index = 0;
  let blockKey = 0;

  while (index < lines.length) {
    const line = lines[index];
    if (!line.trim()) {
      index += 1;
      continue;
    }

    const fence = /^ {0,3}```\s*([\w+-]*)\s*$/.exec(line);
    if (fence) {
      const codeLines: string[] = [];
      index += 1;
      while (index < lines.length && !/^ {0,3}```\s*$/.test(lines[index])) {
        codeLines.push(lines[index]);
        index += 1;
      }
      if (index < lines.length) index += 1;
      blocks.push(<pre key={`block-${blockKey}`}><code className={fence[1] ? `language-${fence[1]}` : undefined}>{codeLines.join("\n")}</code></pre>);
      blockKey += 1;
      continue;
    }

    const heading = /^( {0,3})(#{1,6})\s+(.+?)\s*#*\s*$/.exec(line);
    if (heading) {
      const level = heading[2].length;
      const Heading = `h${level}` as ElementType;
      blocks.push(<Heading key={`block-${blockKey}`}>{renderInline(heading[3], `block-${blockKey}`)}</Heading>);
      blockKey += 1;
      index += 1;
      continue;
    }

    if (/^ {0,3}(?:\*\s*){3,}$/.test(line) || /^ {0,3}(?:-\s*){3,}$/.test(line) || /^ {0,3}(?:_\s*){3,}$/.test(line)) {
      blocks.push(<hr key={`block-${blockKey}`} />);
      blockKey += 1;
      index += 1;
      continue;
    }

    if (/^ {0,3}>/.test(line)) {
      const quoteLines: string[] = [];
      while (index < lines.length && /^ {0,3}>/.test(lines[index])) {
        quoteLines.push(lines[index].replace(/^ {0,3}>\s?/, ""));
        index += 1;
      }
      blocks.push(<blockquote key={`block-${blockKey}`}>{renderBlocks(quoteLines.join("\n"))}</blockquote>);
      blockKey += 1;
      continue;
    }

    if (line.includes("|") && isTableDivider(lines[index + 1] || "")) {
      const headers = splitTableRow(line);
      const rows: string[][] = [];
      index += 2;
      while (index < lines.length && lines[index].trim() && lines[index].includes("|")) {
        rows.push(splitTableRow(lines[index]));
        index += 1;
      }
      blocks.push(<div className="workbench-markdown-table-wrap" key={`block-${blockKey}`}><table><thead><tr>{headers.map((cell, cellIndex) => <th key={`head-${cellIndex}`}>{renderInline(cell, `block-${blockKey}-head-${cellIndex}`)}</th>)}</tr></thead><tbody>{rows.map((row, rowIndex) => <tr key={`row-${rowIndex}`}>{headers.map((_, cellIndex) => <td key={`cell-${rowIndex}-${cellIndex}`}>{renderInline(row[cellIndex] || "", `block-${blockKey}-${rowIndex}-${cellIndex}`)}</td>)}</tr>)}</tbody></table></div>);
      blockKey += 1;
      continue;
    }

    const listItem = /^(\s*)([-+*]|\d+\.)\s+(.+)$/.exec(line);
    if (listItem) {
      const ordered = /\d+\./.test(listItem[2]);
      const items: string[] = [];
      while (index < lines.length) {
        const item = /^(\s*)([-+*]|\d+\.)\s+(.+)$/.exec(lines[index]);
        if (!item || /\d+\./.test(item[2]) !== ordered) break;
        items.push(item[3]);
        index += 1;
      }
      const List = ordered ? "ol" : "ul";
      blocks.push(<List key={`block-${blockKey}`}>{items.map((item, itemIndex) => <li key={`item-${itemIndex}`}>{renderInline(item, `block-${blockKey}-${itemIndex}`)}</li>)}</List>);
      blockKey += 1;
      continue;
    }

    const paragraph: string[] = [line];
    index += 1;
    while (index < lines.length && lines[index].trim() && !isBlockStart(lines, index)) {
      paragraph.push(lines[index]);
      index += 1;
    }
    blocks.push(<p key={`block-${blockKey}`}>{inlineWithBreaks(paragraph.join("\n"), `block-${blockKey}`)}</p>);
    blockKey += 1;
  }

  return blocks;
};

export default function MarkdownContent({ content }: MarkdownContentProps) {
  return <div className="workbench-message-markdown">{renderBlocks(content)}</div>;
}
