export interface ManifestDto {
  id: number;
  code: string;
  clinicName: string;
  status: ManifestStatus;
  sentAt: string;
  receivedAt?: string;
  closedAt?: string;
  totalSpecimens: number;
  receivedCount: number;
  pendingCount: number;
  flaggedCount: number;
  discrepancyCount: number;
  specimens?: SpecimenDto[];
  discrepancies?: DiscrepancyDto[];
}

export interface SpecimenDto {
  id: number;
  code: string;
  patientId: string;
  site?: string;
  provider?: string;
  status: SpecimenStatus;
  isOffManifest: boolean;
  receivedAt?: string;
  flaggedAt?: string;
}

export interface DiscrepancyDto {
  id: number;
  type: DiscrepancyType;
  status: DiscrepancyStatus;
  description: string;
  createdAt: string;
  specimenId?: number;
  specimenCode?: string;
}

export interface ApiResponse<T> {
  success: boolean;
  data?: T;
  error?: string;
  message?: string;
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

export interface FlagSpecimenRequest {
  note: string;
}

export interface AddOffManifestSpecimenRequest {
  code: string;
  patientId: string;
  site?: string;
  provider?: string;
  note: string;
}
