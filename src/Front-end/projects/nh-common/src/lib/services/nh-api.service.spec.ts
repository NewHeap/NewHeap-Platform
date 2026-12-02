import {
  HttpHeaders,
  HttpParams,
  provideHttpClient
} from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting
} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {BehaviorSubject, lastValueFrom, of} from 'rxjs';
import {encode} from '@msgpack/msgpack';

import {NhAuthorization} from '../models/auth.models';
import {NhCommonModuleConfig} from '../models/config.models';
import {CollectionHttpRequestOptions, HttpRequestOptions, SimpleCollectionHttpRequestOptions} from '../models/http.models';
import {NhApiService} from './nh-api.service';
import {NhAuthService} from './nh-auth.service';
import {NhBaseApiService} from './nh-base-api.service';

describe('NhApiService PATCH requests', () => {
  let apiService: NhApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: NhCommonModuleConfig,
          useValue: new NhCommonModuleConfig({
            apiBaseUrl: '/api',
            language: 'en',
            culture: 'en-US'
          })
        },
        {
          provide: NhAuthService,
          useValue: {
            authSubject: new BehaviorSubject<NhAuthorization | undefined>(undefined)
          }
        }
      ]
    });

    apiService = TestBed.inject(NhApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('sends the supplied partial object with PATCH and regular request options', () => {
    const partialUpdate = {status: 'Active', description: null};
    const options = new HttpRequestOptions({
      headers: new HttpHeaders({'X-Sample': 'partial-update'}),
      params: new HttpParams().set('language', 'nl')
    });

    apiService.patch<void>('/api/projects/project-id', partialUpdate, options).subscribe();

    const request = httpTesting.expectOne('/api/projects/project-id?language=nl&culture=en-US');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual(partialUpdate);
    expect(request.request.headers.get('Content-Type')).toBe('application/json; charset=utf-8');
    expect(request.request.headers.get('X-Sample')).toBe('partial-update');
    expect(request.request.withCredentials).toBeTrue();

    request.flush(null, {status: 204, statusText: 'No Content'});
  });

  it('exposes the TaskResult convenience wrapper for PATCH', async () => {
    const resultPromise = apiService.patchResult<{id: string}>(
      '/api/projects/project-id',
      {description: 'Updated'}
    );

    const request = httpTesting.expectOne('/api/projects/project-id?language=en&culture=en-US');
    expect(request.request.method).toBe('PATCH');
    request.flush({id: 'project-id'});

    const result = await resultPromise;
    expect(result.data).toEqual({id: 'project-id'});
  });

  it('sends countOnly only when a collection request asks for the count alone', () => {
    const counted = new CollectionHttpRequestOptions({page: 1, itemsPerPage: 1, countOnly: true})
      .isIn('status', []);
    const notCounted = new CollectionHttpRequestOptions({page: 1, itemsPerPage: 30, countOnly: false});
    const simple = new SimpleCollectionHttpRequestOptions({page: 1, itemsPerPage: 1, countOnly: true});

    apiService.getCollection('/api/projects', counted).subscribe();
    apiService.getCollection('/api/projects', notCounted).subscribe();
    apiService.getSimpleCollection('/api/projects/public', simple).subscribe();

    const requests = httpTesting.match(r => r.url.startsWith('/api/projects'));
    expect(requests.length).toBe(3);
    expect(requests[0].request.params.get('countOnly')).toBe('true');
    expect(JSON.parse(requests[0].request.params.get('filter')!)).toEqual([
      {key: 'status', operator: 'IN', value: [], ands: [], ors: []}
    ]);
    expect(requests[1].request.params.has('countOnly')).toBeFalse();
    expect(requests[2].request.params.get('countOnly')).toBe('true');
    requests.forEach(request => request.flush({page: 1, itemsPerPage: 1, totalCount: 0, resultCount: 0, items: []}));
  });

  it('decodes a MessagePack collection response with a decoder that loads on demand', async () => {
    const options = new CollectionHttpRequestOptions({page: 1, itemsPerPage: 10});
    Object.assign(options, {responseType: 'arraybuffer'});
    const collection = {page: 1, itemsPerPage: 10, totalItems: 1, items: [{id: 'project-id', name: 'Alpha'}]};

    const resultPromise = lastValueFrom(apiService.getCollection<{id: string, name: string}>('/api/projects', options));

    const request = httpTesting.expectOne(r => r.url === '/api/projects');
    expect(request.request.responseType).toBe('arraybuffer');
    const body = encode(collection);
    request.flush(body.buffer.slice(body.byteOffset, body.byteOffset + body.byteLength));

    expect(await resultPromise).toEqual(collection as never);
  });
});

describe('NhBaseApiService partial updates', () => {
  it('targets the entity route through NhApiService.patch', () => {
    const apiService = jasmine.createSpyObj<NhApiService>('NhApiService', ['patch']);
    apiService.patch.and.returnValue(of(undefined));
    const requestOptions = new HttpRequestOptions();
    const partialUpdate = {status: 'Active'};

    TestBed.configureTestingModule({
      providers: [
        {provide: NhAuthService, useValue: {}},
        {
          provide: NhCommonModuleConfig,
          useValue: new NhCommonModuleConfig({apiBaseUrl: '/api'})
        },
        {provide: NhApiService, useValue: apiService}
      ]
    });

    const service = TestBed.runInInjectionContext(() => new TestProjectApiService());
    service.updatePartial<void>('project-id', partialUpdate, requestOptions).subscribe();

    expect(apiService.patch).toHaveBeenCalledOnceWith(
      '/api/projects/project-id',
      partialUpdate,
      requestOptions
    );
  });
});

class TestProjectApiService extends NhBaseApiService {
  constructor() {
    super('projects');
  }
}
