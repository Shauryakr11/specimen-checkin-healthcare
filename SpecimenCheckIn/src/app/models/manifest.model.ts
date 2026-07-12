export interface Manifest {
  id: number;
  code: string;
  clinicName: string;
  status: ManifestStatus;
  sentAt: Date;
  receivedAt?: Date;
  closedAt?: Date;
  totalSpecimens: number;
  receivedCount: number;
  pendingCount: number;
  flaggedCount: number;
  discrepancyCount: number;
  specimens?: Specimen[];
  discrepancies?: Discrepancy[];
}

export interface Specimen {
  id: number;
  code: string;
  patientId: string;
  site?: string;
  provider?: string;
  status: SpecimenStatus;
  isOffManifest: boolean;
  receivedAt?: Date;
  flaggedAt?: Date;
}

export interface Discrepancy {
  id: number;
  type: DiscrepancyType;
  status: DiscrepancyStatus;
  description: string;
  createdAt: Date;
  specimenId?: number;
  specimenCode?: string;
}

export enum ManifestStatus {
  InTransit = 'InTransit',
  Open = 'Open',
  Closed = 'Closed',
  ClosedWithDiscrepancy = 'ClosedWithDiscrepancy'
}

export enum SpecimenStatus {
  Pending = 'Pending',
  Received = 'Received',
  Flagged = 'Flagged',
  Added = 'Added'
}

export enum DiscrepancyType {
  Missing = 'Missing',
  OffManifest = 'OffManifest',
  Damaged = 'Damaged',
  Other = 'Other'
}

export enum DiscrepancyStatus {
  Open = 'Open',
  Resolved = 'Resolved',
  Escalated = 'Escalated'
}

export interface ApiResponse<T> {
  success: boolean;
  data?: T;
  error?: string;
  message?: string;
}
