# FileMind.PythonAnalyzer

MVP에서는 C# 앱이 `IFileAnalyzerClient`의 No-Op 구현을 사용합니다.

다음 단계에서 이 폴더는 두 방식 중 하나로 연결할 수 있습니다.

- HTTP API: FastAPI 서버를 띄우고 C#에서 이미지 임베딩/문서 태그 추천 엔드포인트 호출
- CLI: C# Worker가 Python 스크립트를 프로세스로 호출하고 JSON 결과 수신

권장 엔드포인트 초안:

- `POST /analyze/image-embedding`
- `POST /analyze/document-tags`

권장 CLI 초안:

```powershell
python analyzer_cli.py image-embedding --path "C:\files\a.jpg"
python analyzer_cli.py document-tags --path "C:\files\a.txt"
```
