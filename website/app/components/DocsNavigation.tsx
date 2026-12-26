'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { useState } from 'react';

const sections = [
  { title: 'Getting started', pages: [
    ['Overview', ''], ['Publish your first message', 'getting-started'],
    ['In-process mediator', 'mediator'],
  ] },
  { title: 'Messaging concepts', pages: [
    ['Messaging model', 'concepts'], ['Messages and contracts', 'concepts/messages'],
    ['Send, publish, request', 'concepts/message-intent'], ['Receive endpoints', 'concepts/receive-endpoints'],
    ['Routing and topology', 'concepts/routing-topology'], ['Consumers and dispatch', 'concepts/consumers'],
    ['Requests and responses', 'concepts/requests'], ['Retries and faults', 'concepts/reliability'],
    ['Distributed systems fundamentals', 'distributed-systems'],
  ] },
  { title: 'Transports', pages: [
    ['RabbitMQ', 'rabbitmq'], ['Azure Service Bus', 'azure-service-bus'], ['Amazon SQS/SNS', 'amazon-sqs'],
    ['MQTT', 'mqtt'],
  ] },
  { title: 'Feature guides', pages: [
    ['Consumer methods', 'consumer-methods'], ['Filters and middleware', 'filters'],
    ['Transactional outbox', 'transactional-outbox'], ['Scheduling', 'scheduling'],
    ['Testing', 'testing'], ['Runtime monitoring', 'runtime-monitoring'],
  ] },
  { title: 'Languages and frameworks', pages: [
    ['Java dependency injection', 'java-adoption'], ['Kotlin (experimental)', 'kotlin'],
    ['.NET Native AOT', 'native-aot'], ['.NET 11 unions', 'dotnet-11-unions'], ['Raven (preview)', 'raven'],
  ] },
  { title: 'Compatibility and migration', pages: [
    ['Library scope', 'why-myservicebus'], ['Supported versions', 'supported-versions'],
    ['Platform parity', 'platform-parity'], ['Interoperability', 'interoperability'],
    ['NServiceBus', 'nservicebus'], ['Migrate from MassTransit', 'migrate-from-masstransit'],
    ['Migrate from MediatR', 'migrate-from-mediatr'],
  ] },
];

export default function DocsNavigation() {
  const pathname = usePathname().replace(/\/$/, '') || '/docs';
  const [query, setQuery] = useState('');
  const [open, setOpen] = useState(false);
  const term = query.trim().toLowerCase();
  const matches = sections.map(({ title, pages }) => ({
    title,
    pages: pages.filter(([label, slug]) => (title + ' ' + label + ' ' + slug).toLowerCase().includes(term)),
  })).filter(({ pages }) => pages.length);

  return (
    <aside className="docs-sidebar">
      <button className="topics-toggle" aria-expanded={open} aria-controls="topic-menu" onClick={() => setOpen(!open)}>
        Documentation topics <span aria-hidden="true">{open ? '−' : '+'}</span>
      </button>
      <div id="topic-menu" className={open ? 'topics is-open' : 'topics'}>
        <input type="search" aria-label="Filter topics" placeholder="Filter topics…" value={query} onChange={(e) => setQuery(e.target.value)} />
        <nav aria-label="Documentation topics">
          {matches.map(({ title, pages }) => (
            <section key={title}>
              <h2>{title}</h2>
              {pages.map(([label, slug]) => {
                const href = slug ? '/docs/' + slug : '/docs';
                return <Link key={href} href={href} aria-current={pathname === href ? 'page' : undefined}
                  onClick={() => { setOpen(false); setQuery(''); }}>{label}</Link>;
              })}
            </section>
          ))}
          {!matches.length && <p role="status">No matching topics.</p>}
        </nav>
      </div>
    </aside>
  );
}
