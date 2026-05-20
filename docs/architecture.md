# FileMind MVP Architecture

## 목표

FileMind는 Windows 로컬 파일을 SQLite에 인덱싱하고, 이미지/동영상/음악/문서를 분류해 검색과 미리보기를 제공하는 WPF 앱이다. MVP는 AI 분석 자체보다 AI 분석을 붙이기 쉬운 경계와 데이터 구조를 먼저 만든다.

## 프로젝트 구조

```text
FileMind.sln
src/
  FileMind.App/              # C# WPF UI, MVVM, 폴더 선택, 미리보기
  FileMind.Core/             # 모델, SQLite 저장소, 파일 분류, 썸네일, 분석 인터페이스
  FileMind.Worker/           # 비동기 재귀 스캔과 변경 파일 인덱싱
FileMind.PythonAnalyzer/     # 향후 Python HTTP/CLI 분석 엔진
data/
  app.db                     # 실행 시 생성
  thumbnails/                # 이미지/동영상 썸네일 캐시
  models/                    # 향후 AI 모델 저장소
docs/
  architecture.md
```

## 계층 설계

### FileMind.App

- `MainWindow.xaml`: 탐색기형 3분할 UI
  - 좌측: 등록 루트 폴더 목록
  - 중앙: 파일 목록 DataGrid
  - 우측: 이미지/동영상 미리보기와 상세 정보
- `MainViewModel`: 폴더 등록, 스캔 실행, 검색, 페이지 이동, 선택 파일 상태 관리
- `FolderPicker`: Windows 폴더 선택 대화상자
- `RelayCommand`, `AsyncRelayCommand`: 외부 MVVM 패키지 없이 명령 처리

### FileMind.Core

- `FileRecord`: DB의 `files` 테이블과 대응되는 파일 메타데이터 모델
- `RootFolderRecord`: 등록 루트 폴더 모델
- `FileRepository`: SQLite 초기화, upsert, 검색, 논리 삭제 처리
- `FileTypeClassifier`: 확장자 기반 파일 타입 분류
- `ThumbnailGenerator`: 이미지 WIC 썸네일, 동영상 FFmpeg 썸네일 생성
- `IFileAnalyzerClient`: 향후 Python 분석 엔진 연결 경계
- `NoOpFileAnalyzerClient`: MVP 기본 분석 클라이언트

### FileMind.Worker

- `FileIndexingWorker`: 루트 폴더 재귀 스캔, 변경 감지, 해시 생성, 썸네일 생성, DB 반영
- `IndexingProgress`: UI 상태 표시용 진행 정보
- `IndexingSummary`: 스캔 완료 결과

## SQLite 스키마

핵심 테이블:

- `root_folders`: 사용자가 등록한 관리 루트 폴더
- `files`: 파일 경로, 이름, 타입, 크기, 생성/수정일, 해시, 썸네일, 분석 상태, `is_deleted`
- `tags`, `file_tags`: 향후 자동/수동 태그
- `file_embeddings`: 향후 이미지/문서 벡터 저장

`files.full_path`는 `UNIQUE`로 중복 저장을 방지한다. 삭제된 파일은 바로 제거하지 않고 `is_deleted = 1`, `deleted_at`으로 표시한다.

## MVP 구현 흐름

1. 앱 시작 시 `data/app.db`를 만들고 SQLite 스키마를 초기화한다.
2. 사용자가 `폴더 추가`를 누르면 루트 폴더를 선택한다.
3. `FileIndexingWorker`가 비동기로 하위 파일을 재귀 스캔한다.
4. 확장자로 `Image`, `Video`, `Music`, `Document`, `Unknown`을 분류한다.
5. 새 파일 또는 수정된 파일만 SHA-256 해시와 썸네일을 다시 만든다.
6. 이미지 썸네일은 WPF/WIC 디코더로 생성한다.
7. 동영상 썸네일은 `ffmpeg`가 PATH에 있으면 생성하고, 실패해도 앱은 계속 동작한다.
8. 중앙 파일 목록은 한 페이지 500개 단위로 표시하고 DataGrid 가상화를 켠다.
9. 파일명 검색은 SQLite `LIKE` 조건으로 처리한다.
10. 파일 선택 시 우측 패널에 상세 정보와 미리보기를 표시한다.

## 다음 단계

- `FileSystemWatcher` 기반 실시간 변경 감지
- 문서 텍스트 추출과 FTS5 전문 검색
- Python Analyzer HTTP/CLI 실제 구현
- 이미지 임베딩 생성 후 `file_embeddings.vector` 저장
- 유사 이미지 그룹 테이블과 검색 UI
- 태그 추천 결과를 `tags`, `file_tags`에 저장
