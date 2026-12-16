/**
 * Subject sets composed in the administration (AO-9): over a gateway resource that code declares as a
 * source (`AddGatewaySubjectSource`), an administrator chooses the filters and order the gateway offers and
 * the most subjects a tick starts. A data schedule names a set as it names one in code; a tick reads it with
 * the delegated gateway reads of the schedule's agent.
 */

/** A filter field a source offers: its key, type, operators and, for an enum, its values. */
export interface SubjectSourceField {
  key: string;
  type: string;
  operators: string[];
  enumValues?: string[] | null;
}

/** A gateway resource code declares as a source of subject sets, with what the gateway offers for it. */
export interface SubjectSource {
  /** The source's name: its gateway resource. */
  name: string;
  /** The object type of the objects it lists. */
  subjectType: string;
  /** The result field that holds an object's id. */
  idField: string;
  /** The most subjects a set over it may start per tick. */
  maxSubjectsPerTick: number;
  /** Whether the gateway publishes the resource with a `query` operation now. */
  available: boolean;
  /** The resource's invariant title, `null` when it is not available. */
  title: string | null;
  filterFields: SubjectSourceField[];
  orderFields: string[];
}

/** One filter of a subject set: a filter field, one of its operators and the value. */
export interface SubjectSetFilter {
  key: string;
  operator: string;
  value: string | null;
}

/** The directions of a subject set's order. */
export type SubjectSetDirection = 'asc' | 'desc';

/** One order of a subject set: an order field and its direction. */
export interface SubjectSetOrder {
  key: string;
  direction: SubjectSetDirection;
}

/** A data trigger that names a subject set. */
export interface SubjectSetUse {
  agentId: string;
  triggerId: string;
}

/** The live version of a subject set. */
export interface SubjectSet {
  name: string;
  version: number;
  description: string;
  source: string;
  /** The object type of its source, `null` when code no longer declares the source. */
  subjectType: string | null;
  filters: SubjectSetFilter[];
  orderBy: SubjectSetOrder[];
  maxSubjectsPerTick: number;
  changedAt: string;
  changedBy: string;
  reason: string | null;
  /** Whether data schedules may read it now. */
  inEffect: boolean;
  /** Why it is out of effect, such as `unknown-subject-source`. */
  problem: string | null;
  /** The data triggers that name it; a set they name cannot be removed. */
  usedBy: SubjectSetUse[];
}

/** Response of `GET admin/subject-sets`. */
export interface SubjectSets {
  sources: SubjectSource[];
  sets: SubjectSet[];
  /** The most objects a preview lists. */
  maxPreviewSubjects: number;
}

/** One version of a subject set, for its history. */
export interface SubjectSetVersion {
  version: number;
  /** `live` or `superseded`. */
  status: string;
  description: string;
  source: string;
  filters: SubjectSetFilter[];
  orderBy: SubjectSetOrder[];
  maxSubjectsPerTick: number;
  createdAt: string;
  createdBy: string;
  reason: string | null;
}

/** Body of `PUT admin/subject-sets/{name}` and of `POST admin/subject-sets/preview`. */
export interface SubjectSetRequest {
  description: string | null;
  source: string | null;
  filters?: SubjectSetFilter[] | null;
  orderBy?: SubjectSetOrder[] | null;
  maxSubjectsPerTick: number | null;
  /** The live version the change was made on; `null` for a new set. */
  expectedVersion?: number | null;
  reason?: string | null;
}

/** An object a subject set selects, with its name when the application describes it. */
export interface SubjectSetPreviewSubject {
  type: string;
  id: string;
  displayName: string | null;
}

/** Response of `POST admin/subject-sets/preview`: read with the administrator's own rights. */
export interface SubjectSetPreview {
  /** How many objects match the filters for the administrator; `null` when the API does not count. */
  count: number | null;
  /** The most a tick starts. */
  maxSubjectsPerTick: number;
  /** The first objects in the set's order, at most the preview's bound. */
  subjects: SubjectSetPreviewSubject[];
}

/** The bounds of a subject set, as the server checks them. */
export const NH_ASSISTANT_SUBJECT_SET_LIMITS = {
  name: 100,
  description: 300,
  filters: 10,
  orderFields: 3,
  value: 200,
  reason: 500
} as const;
