import {HttpHeaders, HttpParams} from "@angular/common/http";

export interface IHttpRequestOptions {
  headers?: HttpHeaders;
  observe?: 'body';
  params?: HttpParams;
  reportProgress?: boolean;
  responseType?: 'json' | 'blob' | 'text' | 'arraybuffer';
  withCredentials?: boolean;
}

export class HttpRequestOptions implements IHttpRequestOptions {
  headers?: HttpHeaders;
  observe?: 'body';
  params?: HttpParams;
  reportProgress?: boolean;
  responseType?: 'json';
  withCredentials?: boolean;

  public constructor(init?: Partial<HttpRequestOptions>) {
    Object.assign(this, init);
  }
}

export class HttpRequestOptionsArrayBuffer implements IHttpRequestOptions {
  headers?: HttpHeaders;
  observe?: 'body';
  params?: HttpParams;
  reportProgress?: boolean;
  responseType?: 'arraybuffer';
  withCredentials?: boolean;

  public constructor(init?: Partial<HttpRequestOptions>) {
    Object.assign(this, init);
  }
}

export class HttpRequestOptionsText implements IHttpRequestOptions {
  headers?: HttpHeaders;
  observe?: 'body';
  params?: HttpParams;
  reportProgress?: boolean;
  responseType?: 'text';
  withCredentials?: boolean;

  public constructor(init?: Partial<HttpRequestOptionsText>) {
    Object.assign(this, init);
  }
}

export interface IHttpDownloadRequestOptions extends IHttpRequestOptions {
  responseType?: 'blob';
}

export class HttpDownloadRequestOptions implements IHttpDownloadRequestOptions {
  headers?: HttpHeaders;
  observe?: 'body';
  params?: HttpParams;
  reportProgress?: boolean;
  responseType?: 'blob';
  withCredentials?: boolean;

  public constructor(init?: Partial<HttpDownloadRequestOptions>) {
    Object.assign(this, init);
  }
}

export interface ISimpleCollectionHttpRequestOptions extends IHttpRequestOptions {
  page: number;
  itemsPerPage: number;
  /**
   * Asks for the count alone: the response keeps its envelope with an empty `items` list, a
   * `resultCount` of 0 and the full `totalCount`. Sent as `countOnly=true` only when `true`.
   */
  countOnly?: boolean;
}

export class SimpleCollectionHttpRequestOptions extends HttpRequestOptions implements ISimpleCollectionHttpRequestOptions {
  page: number = 1;
  itemsPerPage: number = 30;
  countOnly?: boolean;

  public constructor(init?: Partial<SimpleCollectionHttpRequestOptions>) {
    super(init);
    Object.assign(this, init);
  }
}

export interface ISearchableCollectionHttpRequestOptions extends ISimpleCollectionHttpRequestOptions {
  search?: string;
}

export class SearchableCollectionHttpRequestOptions extends SimpleCollectionHttpRequestOptions implements ISearchableCollectionHttpRequestOptions {
  search: string | undefined;

  public constructor(init?: Partial<SearchableCollectionHttpRequestOptions>) {
    super(init);
    Object.assign(this, init);
  }
}

export interface ICollectionHttpRequestOptions extends ISearchableCollectionHttpRequestOptions {
  orderBy: OrderByRequestOptions[];
  filter: FilterRequestOptions[];
}

export class CollectionHttpRequestOptions extends SearchableCollectionHttpRequestOptions implements ICollectionHttpRequestOptions {
  orderBy: OrderByRequestOptions[] = [];
  filter: FilterRequestOptions[] = [];

  public constructor(init?: Partial<CollectionHttpRequestOptions>) {
    super(init);
    Object.assign(this, init);
  }

  public or(condition: FilterRequestOptions): this {
    if (this.filter.length == 0) {
      this.filter = [condition];
      return this;
    }

    if (this.filter.length == 1) {
      this.filter[0].ors.push(condition);
    } else {
      this.filter[0]
        .andArray(this.filter.slice(1))
        .or(condition)
      ;
    }
    return this;
  }

  public and(condition: FilterRequestOptions): this {
    this.filter.push(condition);
    return this;
  }

  public equals(key: string, value: any, tag?: string): this {
    this.and(FilterRequestOptions.equals(key, value, tag));
    return this;
  }

  public notEquals(key: string, value: any, tag?: string): this {
    this.and(FilterRequestOptions.notEquals(key, value, tag));
    return this;
  }

  public isIn(key: string, value: any[], tag?: string): this {
    this.and(FilterRequestOptions.in(key, value, tag));
    return this;
  }

  public isNotIn(key: string, value: any[], tag?: string): this {
    this.and(FilterRequestOptions.notIn(key, value, tag));
    return this;
  }

  public lessThan(key: string, value: any, tag?: string): this {
    this.and(FilterRequestOptions.lessThan(key, value, tag));
    return this;
  }

  public lessThanOrEqual(key: string, value: any, tag?: string): this {
    this.and(FilterRequestOptions.lessThanOrEqual(key, value, tag));
    return this;
  }

  public greaterThan(key: string, value: any, tag?: string): this {
    this.and(FilterRequestOptions.greaterThan(key, value, tag));
    return this;
  }

  public greaterThanOrEqual(key: string, value: any, tag?: string): this {
    this.and(FilterRequestOptions.greaterThanOrEqual(key, value, tag));
    return this;
  }

  public like(key: string, value: string, tag?: string): this {
    this.and(FilterRequestOptions.like(key, value, tag));
    return this;
  }

  /** Keeps the rows whose text does not match the `LIKE` pattern, rows without text included. */
  public notLike(key: string, value: string, tag?: string): this {
    this.and(FilterRequestOptions.notLike(key, value, tag));
    return this;
  }

  public order(key: string, direction: 'ASC' | 'DESC'): this {
    this.orderBy.push(new OrderByRequestOptions({key, direction}));
    return this;
  }

  public orderByFirst(propertyName: string, collectionItemProperty: string, direction: 'ASC' | 'DESC'): this {
    this.orderBy.push(new OrderByRequestOptions({
      key: `${propertyName}.{first:${direction}}${collectionItemProperty}`
      , direction
    }));
    return this;
  }

  public orderByLast(propertyName: string, collectionItemProperty: string, direction: 'ASC' | 'DESC'): this {
    this.orderBy.push(new OrderByRequestOptions({
      key: `${propertyName}.{last:${direction}}${collectionItemProperty}`
      , direction
    }));
    return this;
  }

  public orderAsc(key: string): this {
    return this.order(key, 'ASC');
  }

  public orderDesc(key: string): this {
    return this.order(key, 'DESC');
  }
}

export interface ISimpleCollectionHttpResponse<T> {
  page?: number;
  itemsPerPage?: number;
  resultCount?: number;
  totalCount?: number;
  items?: T[];
}

export class SimpleCollectionHttpResponse<T> implements ISimpleCollectionHttpResponse<T> {
  page = 1;
  itemsPerPage = 10;
  resultCount: number = 0;
  totalCount: number = 0;
  items: T[] = [];

  public constructor(init?: Partial<SimpleCollectionHttpResponse<T>>) {
    Object.assign(this, init);
  }
}

export interface ICollectionHttpResponse<T> extends ISimpleCollectionHttpResponse<T> {
  orderBy?: OrderByRequestOptions[];
  filter?: FilterRequestOptions[];
  search?: string;
}

export class CollectionHttpResponse<T> extends SimpleCollectionHttpResponse<T> implements ICollectionHttpResponse<T> {
  orderBy: OrderByRequestOptions[] = [];
  filter: FilterRequestOptions[] = [];
  search = '';

  public constructor(init?: Partial<CollectionHttpResponse<T>>) {
    super(init);
    Object.assign(this, init);
  }
}

export class OrderByRequestOptions {
  key: string = '';
  direction: 'ASC' | 'DESC' = 'ASC';

  public constructor(init?: Partial<OrderByRequestOptions>) {
    Object.assign(this, init);
  }
}

export class FilterRequestOptions {
  tag: string | undefined;
  key: string = '';
  value: any;
  operator: string = '==';
  ands: Array<FilterRequestOptions> = [];
  ors: Array<FilterRequestOptions> = [];

  public static mergeToAndFilters(filters: Array<FilterRequestOptions>): FilterRequestOptions | null {
    let mainFilter = null;
    for (const filter of filters) {
      if (!filter.value || filter.value == null || filter.value.length < 1) {
        continue;
      }

      if (mainFilter == null) {
        mainFilter = filter;
      } else {
        mainFilter.ands.push(filter);
      }
    }

    return mainFilter;
  }

  public static mergeToOrFilters(filters: Array<FilterRequestOptions>): FilterRequestOptions | null {
    let mainFilter = null;

    for (const filter of filters) {
      if (!filter.value || filter.value == null || filter.value.length < 1) {
        continue;
      }

      if (mainFilter == null) {
        mainFilter = filter;
      } else {
        mainFilter.ors.push(filter);
      }
    }

    return mainFilter;
  }

  public and(options: FilterRequestOptions) {
    this.ands.push(options);
    return this;
  }

  public andArray(options: FilterRequestOptions[]) {
    this.ands.push(...options);
    return this;
  }

  public or(options: FilterRequestOptions) {
    this.ors.push(options);
    return this;
  }

  public orArray(options: FilterRequestOptions[]) {
    this.ors.push(...options);
    return this;
  }

  public static like(key: string, value: string, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: 'LIKE',
      value: value,
      tag: tag
    });
  }

  /** Keeps the rows whose text does not match the `LIKE` pattern, rows without text included. */
  public static notLike(key: string, value: string, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: 'NOT LIKE',
      value: value,
      tag: tag
    });
  }

  public static in(key: string, value: any[], tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: 'IN',
      value: value,
      tag: tag
    });
  }

  public static notIn(key: string, value: any[], tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: 'NOT IN',
      value: value,
      tag: tag
    });
  }

  public static lessThan(key: string, value: any, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: '<',
      value: value,
      tag: tag
    });
  }

  public static lessThanOrEqual(key: string, value: any, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: '<=',
      value: value,
      tag: tag
    });
  }

  public static greaterThan(key: string, value: any, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: '>',
      value: value,
      tag: tag
    });
  }

  public static greaterThanOrEqual(key: string, value: any, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: '>=',
      value: value,
      tag: tag
    });
  }

  public static equals(key: string, value: any, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: '==',
      value: value,
      tag: tag
    })
  }

  public static notEquals(key: string, value: any, tag?: string) {
    return new FilterRequestOptions({
      key: key,
      operator: '!=',
      value: value,
      tag: tag
    })
  }


  public constructor(init?: Partial<FilterRequestOptions>) {
    Object.assign(this, init);
  }
}
