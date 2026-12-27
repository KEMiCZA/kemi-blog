export interface CvSkillGroup {
  category: string;
  items: string[];
}

export interface CvExperience {
  period: string;
  role: string;
  sector: string;
  highlights: string[];
}

export interface CvOpenSource {
  name: string;
  description: string;
  url?: string;
  label?: string;
}

export interface CvEducation {
  degree: string;
  institution: string;
  period: string;
}

export interface CvCertification {
  name: string;
}

export interface CvLanguage {
  name: string;
  level: string;
}

export interface CvData {
  name: string;
  location: string;
  headline: string;
  profile: string;
  coreStack: CvSkillGroup[];
  experience: CvExperience[];
  openSource: CvOpenSource[];
  education: CvEducation[];
  certifications: CvCertification[];
  languages: CvLanguage[];
}

export const cvData: CvData = {
  name: 'Kemal Sinanagic',
  location: 'Antwerp, Belgium',
  headline: 'Senior .NET & Azure Systems Architect',
  profile:
    'Senior .NET & Azure Systems Architect with 10+ years of experience designing backend platforms, high-volume document automation, and enterprise integrations across regulated and data-intensive sectors. Focused on maintainable cloud architecture, standardized IaC and CI/CD delivery, automated E2E verification, and pragmatic AI-accelerated engineering workflows.',
  coreStack: [
    {
      category: 'Backend & Languages',
      items: ['C#', '.NET (5–10 & Framework)', 'ASP.NET Core', 'TypeScript', 'PowerShell', 'SQL', 'x86/x64 MASM'],
    },
    {
      category: 'Cloud & Integration',
      items: ['Microsoft Azure', 'Azure Functions / WebJobs', 'Dynamics 365 F&O / CRM', 'REST & SOAP Services', 'ADFS / Entra ID'],
    },
    {
      category: 'Automation & Platforms',
      items: ['Digital Mailroom Platforms', 'PDF OCR & Manipulation', 'Document Routing', 'SharePoint / CSOM / SPFx / PnP'],
    },
    {
      category: 'Delivery & Quality',
      items: ['Infrastructure as Code (IaC)', 'Azure DevOps CI/CD', 'Playwright E2E Testing', 'AI-Accelerated Prototyping', 'Automated Release Videos'],
    },
  ],
  experience: [
    {
      period: '2019–Present',
      role: 'Lead Backend & Azure Integration Architect',
      sector: 'Enterprise Utility Sector',
      highlights: [
        'Architected a digital mailroom platform from scratch running 25+ automated production processes with PDF OCR/manipulation and routing.',
        'Built Azure backends and enterprise CRM / Dynamics 365 F&O integrations.',
        'Standardized Infrastructure as Code (IaC), Azure DevOps CI/CD pipelines, and Playwright end-to-end testing.',
        'Introduced AI-accelerated prototyping workflows and automated release videos.',
      ],
    },
    {
      period: '2017–2018',
      role: 'Cloud & Integration Engineer',
      sector: 'Banking, Healthcare & Manufacturing',
      highlights: [
        'Built an automated email-extraction pipeline feeding a machine learning platform.',
        'Developed Azure Functions, WebJobs, and external archival integrations.',
        'Delivered PowerShell automation and multi-environment SPFx/PnP provisioning tools.',
      ],
    },
    {
      period: '2015–2017',
      role: 'SharePoint & .NET Integration Developer',
      sector: 'Public Sector, Biotech & Retail',
      highlights: [
        'Designed bidirectional CRM integrations via custom web services and Remote Event Receivers.',
        'Implemented ADFS authentication flows and custom enterprise web components.',
      ],
    },
  ],
  openSource: [
    {
      name: 'PnPjs Contributor',
      description: 'Open-source contributions via GitHub pull requests.',
      url: 'https://github.com/pnp/pnpjs',
      label: 'github.com/pnp/pnpjs',
    },
    {
      name: 'SPFx Ency',
      description: 'End-to-end encrypted SPFx chat webpart for secure internal message exchange.',
      url: 'https://github.com/KEMiCZA/spfx-ency',
      label: 'github.com/KEMiCZA/spfx-ency',
    },
    {
      name: 'MASM x86/x64 Trainer Template',
      description: 'Low-level x86/x64 assembly trainer template published on GitHub.',
      url: 'https://github.com/KEMiCZA',
      label: 'github.com/KEMiCZA',
    },
  ],
  education: [
    {
      degree: 'Applied Computer Science',
      institution: 'AP Hogeschool',
      period: '2011–2014',
    },
  ],
  certifications: [
    { name: 'MCP 70-488' },
    { name: 'Nintex Workflow Pro' },
  ],
  languages: [
    { name: 'Dutch', level: 'Fluent' },
    { name: 'English', level: 'Fluent' },
    { name: 'French', level: 'Basic' },
  ],
};
