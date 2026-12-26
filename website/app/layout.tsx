import type { Metadata } from 'next';
import DocsHeader from './components/DocsHeader';
import DocsNavigation from './components/DocsNavigation';
import GoogleAnalytics from './components/GoogleAnalytics';
import './globals.css';

const isGitHubPages = process.env.GITHUB_ACTIONS === 'true';
const repositoryName = process.env.GITHUB_REPOSITORY?.split('/')[1] ?? 'MyServiceBus';
const repositoryOwner = process.env.GITHUB_REPOSITORY_OWNER ?? 'marinasundstrom';
const siteUrl = isGitHubPages
  ? `https://${repositoryOwner}.github.io/${repositoryName}`
  : 'http://localhost:3000';

const title = 'MyServiceBus documentation';
const description = 'Configure transports, publish messages, and write consumers with MyServiceBus for .NET and the JVM.';

export const metadata: Metadata = {
  title,
  description,
  openGraph: {
    title,
    description,
    type: 'website',
    url: siteUrl,
    images: [{ url: `${siteUrl}/og.png`, width: 1730, height: 909, alt: 'MyServiceBus — Messaging for .NET and the JVM' }],
  },
  twitter: {
    card: 'summary_large_image',
    title,
    description,
    images: [`${siteUrl}/og.png`],
  },
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html data-scroll-behavior="smooth" lang="en" suppressHydrationWarning>
      <body>
        <a className="skip-link" href="#content">Skip to content</a>
        <DocsHeader />
        <div className="docs-frame">
          <DocsNavigation />
          <main className="docs-main" id="content">{children}</main>
        </div>
        <GoogleAnalytics />
      </body>
    </html>
  );
}
